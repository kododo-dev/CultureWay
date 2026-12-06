using Kododo.CultureWay.UI.ImportExport;
using Xunit;

namespace Kododo.CultureWay.Tests.Unit;

public class TranslationFilesTests
{
    private static byte[] Xlsx(string[] cultures, IEnumerable<string> keys) =>
        TranslationFiles.WriteXlsx(cultures, keys.Select(k => (k, (IReadOnlyDictionary<string, string>)new Dictionary<string, string> { [cultures[0]] = "x" })));

    private static ReadResult Read(byte[] content, long maxUnpackedBytes = long.MaxValue) =>
        TranslationFiles.ReadXlsx(content, c => c, new HashSet<string>(), maxUnpackedBytes);

    [Fact]
    public void ReadXlsx_WithinTheLimits_ReadsEveryRow()
    {
        var result = Read(Xlsx(["en"], ["A", "B"]));

        Assert.Null(result.Error);
        Assert.Equal(["A", "B"], result.Entries.Select(e => e.Key));
    }

    [Fact]
    public void ReadXlsx_UnpackedLargerThanTheLimit_IsRefusedBeforeReading()
    {
        var content = Xlsx(["en"], ["A"]);

        var result = Read(content, maxUnpackedBytes: content.Length);

        Assert.Contains("too large once unpacked", result.Error);
    }

    [Fact]
    public void ReadXlsx_MoreRowsThanTheLimit_IsAnError()
    {
        var content = Xlsx(["en"], Enumerable.Range(0, TranslationFiles.MaxXlsxRows).Select(i => $"K{i}"));

        var result = Read(content);

        Assert.Contains($"more than {TranslationFiles.MaxXlsxRows} rows", result.Error);
        Assert.Empty(result.Entries);
    }

    [Fact]
    public void ReadXlsx_MoreColumnsThanTheLimit_IsAnError()
    {
        var cultures = Enumerable.Range(0, TranslationFiles.MaxXlsxColumns).Select(i => $"c{i}").ToArray();

        var result = Read(Xlsx(cultures, ["A"]));

        Assert.Contains($"more than {TranslationFiles.MaxXlsxColumns} columns", result.Error);
    }
}
