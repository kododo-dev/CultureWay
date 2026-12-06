namespace Kododo.CultureWay.UI.DTO;

/// <summary>A value of one key in one language, as the editor shows it.</summary>
/// <param name="Key">The translation key.</param>
/// <param name="Culture">The language.</param>
/// <param name="Value">The store's value, or else the value of the language's own read-only file; empty when <paramref name="IsInherited"/>.</param>
/// <param name="HasExternalDefault">Whether the language's own read-only file (such as <c>Foo.pl.resx</c>) has the key.</param>
/// <param name="ExternalDefaultValue">The value of that file.</param>
/// <param name="InheritedValue">
/// The value the language falls back to without a value of its own: from a parent language or the neutral .resx file.
/// </param>
/// <param name="InheritedFrom">The language <paramref name="InheritedValue"/> comes from, or <c>""</c> for the neutral .resx file.</param>
/// <param name="IsInherited">The language has no value of its own: the pair only carries <paramref name="InheritedValue"/> and counts as missing.</param>
public record TranslationDto(
    string Key,
    string Culture,
    string Value,
    bool HasExternalDefault = false,
    string? ExternalDefaultValue = null,
    string? InheritedValue = null,
    string? InheritedFrom = null,
    bool IsInherited = false);
