using System.Globalization;
using Kododo.CultureWay.Core.Model;
using Kododo.CultureWay.Core.Store;
using Kododo.CultureWay.UI.DTO;

namespace Kododo.CultureWay.UI.ImportExport;

/// <summary>
/// What a file asks to import. Preview and apply take the same input, so the server keeps no state
/// between the two: apply reads the file again and imports what the preview showed, as long as
/// nobody changed the translations in between.
/// </summary>
/// <param name="FileName">Decides the format by its extension: <c>.json</c> or <c>.xlsx</c>.</param>
/// <param name="ContentBase64">The file.</param>
/// <param name="Culture">The language of a JSON file. Excel files name theirs in the header row.</param>
/// <param name="OnlyMissing">Adds values that do not exist yet and leaves existing ones as they are.</param>
internal record ImportInput(string FileName, string ContentBase64, string? Culture, bool OnlyMissing);

/// <summary>
/// What an import changes. <see cref="ToDefault"/> holds the changes whose new value equals the read-only default
/// (for example from a .resx file): they delete the store's value instead of writing it, so the pair follows the
/// source again, as when the same value is typed in the editor.
/// </summary>
internal sealed record ImportPlan(
    string? Error,
    IReadOnlyList<ImportChangeDto> Changes,
    int Unchanged,
    int Kept,
    IReadOnlyList<ImportProblemDto> Problems,
    IReadOnlyList<string> UnknownCultures,
    IReadOnlyCollection<ImportChangeDto>? ToDefault = null)
{
    public static ImportPlan Failed(string error) => new(error, [], 0, 0, [], []);

    public ImportPreviewDto ToPreview() =>
        new(Error, [.. Changes], Unchanged, Kept, [.. Problems], [.. UnknownCultures]);

    /// <summary>The values to write.</summary>
    public IReadOnlyCollection<Translation> ToTranslations() =>
        Changes.Where(c => ToDefault is null || !ToDefault.Contains(c))
            .Select(c => new Translation(c.Key, c.Culture, c.NewValue)).ToArray();

    /// <summary>The pairs to delete from the store, as their new value equals the read-only default.</summary>
    public IReadOnlyCollection<(string Key, string Culture)> ToDelete() =>
        ToDefault is null ? [] : ToDefault.Select(c => (c.Key, c.Culture)).ToArray();
}

/// <summary>An import file as read, before it is compared with the translations.</summary>
internal sealed record ImportFile(ReadResult Read, IReadOnlyList<string> UnknownCultures)
{
    public static ImportFile Failed(string error) => new(ReadResult.Failed(error), []);
}

/// <summary>
/// Compares an import file with the current translations. Import never deletes: keys missing from
/// the file stay as they are.
/// </summary>
internal sealed class ImportPlanner(
    IStore store,
    IEnumerable<IReadOnlySource> readOnlySources,
    CultureWayOptions options,
    EditorOptions editorOptions)
{
    /// <summary>How much larger than the upload limit the unpacked parts of an .xlsx file may be.</summary>
    internal const int MaxXlsxExpansion = 30;

    /// <summary>Reads the file and compares it with the current translations.</summary>
    public async Task<ImportPlan> PlanAsync(ImportInput input, CancellationToken cancellationToken)
    {
        var file = Read(input);
        return await PlanAsync(input, file, cancellationToken);
    }

    /// <summary>
    /// Reads and checks the file without touching the store, so the parsing can run before the editor's write lock.
    /// </summary>
    public ImportFile Read(ImportInput input)
    {
        var content = Decode(input.ContentBase64, editorOptions.MaxImportBytes, out var error);
        if (content is null)
            return ImportFile.Failed(error!);

        var unknownCultures = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
        ReadResult read;
        switch (Path.GetExtension(input.FileName ?? "").ToLowerInvariant())
        {
            case ".json":
                if (string.IsNullOrWhiteSpace(input.Culture))
                    return ImportFile.Failed("Choose the language of the JSON file.");
                var culture = ResolveCulture(input.Culture);
                if (culture is null)
                    return ImportFile.Failed($"'{input.Culture}' is not one of the editor's languages.");
                read = TranslationFiles.ReadJson(content, culture);
                break;
            case ".xlsx":
                read = TranslationFiles.ReadXlsx(content, ResolveCulture, unknownCultures, editorOptions.MaxImportBytes * MaxXlsxExpansion);
                break;
            default:
                return ImportFile.Failed("Only .json and .xlsx files can be imported.");
        }

        return new ImportFile(read, [.. unknownCultures]);
    }

    /// <summary>Compares a file read by <see cref="Read"/> with the current translations.</summary>
    public async Task<ImportPlan> PlanAsync(ImportInput input, ImportFile file, CancellationToken cancellationToken)
    {
        if (file.Read.Error is not null)
            return ImportPlan.Failed(file.Read.Error);

        var read = file.Read;
        var snapshot = await TranslationSnapshot.LoadAsync(store, readOnlySources, cancellationToken);
        var problems = new List<ImportProblemDto>(read.Problems.Select(p => new ImportProblemDto(p.Location, p.Reason)));
        var changes = new List<ImportChangeDto>();
        var toDefault = new HashSet<ImportChangeDto>();
        var seen = new HashSet<(string, string)>();
        int unchanged = 0, kept = 0;

        foreach (var entry in read.Entries)
        {
            if (entry.Key.Length == 0)
            {
                problems.Add(new ImportProblemDto(entry.Location, "The key is empty."));
                continue;
            }

            if (entry.Key != entry.Key.Trim())
            {
                problems.Add(new ImportProblemDto(entry.Location, $"The key \"{entry.Key}\" starts or ends with a space."));
                continue;
            }

            if (!seen.Add((entry.Key, entry.Culture.ToLowerInvariant())))
            {
                problems.Add(new ImportProblemDto(entry.Location, $"\"{entry.Key}\" ({entry.Culture}) appears more than once. The first one is used."));
                continue;
            }

            // A blank value is no translation, as an empty Excel cell: storing it would hide the default and
            // leave a change in the editor that cannot be saved.
            if (string.IsNullOrWhiteSpace(entry.Value))
                continue;

            var current = snapshot.Get(entry.Key, entry.Culture);
            if (current == entry.Value)
                unchanged++;
            else if (current is not null && input.OnlyMissing)
                kept++;
            else
            {
                var change = new ImportChangeDto(entry.Key, entry.Culture, current, entry.Value);
                changes.Add(change);
                // The same rule as in the editor: a value equal to the read-only default is not stored.
                if (string.Equals(snapshot.GetDefault(entry.Key, entry.Culture), entry.Value, StringComparison.Ordinal))
                    toDefault.Add(change);
            }
        }

        return new ImportPlan(null, changes, unchanged, kept, problems, file.UnknownCultures, toDefault);
    }

    private string? ResolveCulture(string code) => options.FindCulture(code);

    private static byte[]? Decode(string? base64, long maxBytes, out string? error)
    {
        error = null;
        if (string.IsNullOrEmpty(base64))
        {
            error = "The file is empty.";
            return null;
        }

        // Checked before decoding, so an oversized upload is refused without allocating it twice.
        if (base64.Length / 4L * 3 > maxBytes)
        {
            error = $"The file is larger than {FormatSize(maxBytes)}.";
            return null;
        }

        try
        {
            var bytes = Convert.FromBase64String(base64);
            if (bytes.Length > maxBytes)
            {
                error = $"The file is larger than {FormatSize(maxBytes)}.";
                return null;
            }
            return bytes;
        }
        catch (FormatException)
        {
            error = "The file could not be read.";
            return null;
        }
    }

    private static string FormatSize(long bytes) => bytes >= 1024 * 1024
        ? (bytes / (1024d * 1024)).ToString("0.#", CultureInfo.InvariantCulture) + " MB"
        : (bytes / 1024d).ToString("0.#", CultureInfo.InvariantCulture) + " KB";
}
