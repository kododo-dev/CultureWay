using System.Globalization;
using Kododo.CultureWay.Core.Model;
using Kododo.CultureWay.Core.Store;

namespace Kododo.CultureWay.Localization;

/// <summary>
/// The order in which a value is looked for, the same for the localizer and the editor. Each culture in the chain is
/// tried in the store and then in its own read-only file (such as <c>Foo.pl.resx</c>), so a value saved in the editor
/// overrides the file of the same culture. After the culture and its parents comes the neutral file (culture
/// <c>""</c>), as with <c>ResourceManager</c>, and then the default culture and its parents.
/// </summary>
internal static class FallbackCultures
{
    /// <summary>The cultures a value for <paramref name="culture"/> is looked up in, in order.</summary>
    internal static IEnumerable<string> For(string culture, string defaultCulture)
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var c in Chain(culture))
            if (seen.Add(c)) yield return c;

        if (seen.Add("")) yield return "";

        foreach (var c in Chain(defaultCulture))
            if (seen.Add(c)) yield return c;
    }

    /// <summary>
    /// The cultures a missing value of <paramref name="culture"/> is inherited from, as the editor shows it: its
    /// parents and the neutral file, without the default culture.
    /// </summary>
    internal static IEnumerable<string> Inherited(string culture) => Chain(culture).Skip(1).Append("");

    /// <summary>The culture as given and its parents, nearest first, without the invariant culture.</summary>
    internal static IEnumerable<string> Chain(string culture)
    {
        if (string.IsNullOrWhiteSpace(culture))
            yield break;

        yield return culture;

        CultureInfo info;
        try
        {
            info = CultureInfo.GetCultureInfo(culture.Trim());
        }
        catch (CultureNotFoundException)
        {
            yield break;
        }

        for (var parent = info.Parent; !string.IsNullOrEmpty(parent.Name); parent = parent.Parent)
            yield return parent.Name;
    }

    /// <summary>
    /// The strings of every read-only source by the culture of their file: a <c>UseResources</c> source also gives the
    /// files of parent cultures and the neutral file (culture <c>""</c>); any other source gives its defaults.
    /// </summary>
    internal static async Task<List<Translation>> ReadFilesAsync(IEnumerable<IReadOnlySource> sources, CancellationToken cancellationToken)
    {
        var files = new List<Translation>();
        foreach (var source in sources)
        {
            files.AddRange(source is ResxReadOnlySource resx
                ? await resx.GetFilesAsync(cancellationToken)
                : await source.GetDefaultsAsync(cancellationToken));
        }
        return files;
    }
}
