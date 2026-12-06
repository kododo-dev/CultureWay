namespace Kododo.CultureWay.UI.DTO;

/// <summary>The value of a pair as the editor showed it before the change, to detect a change made by someone else.</summary>
/// <param name="Key">The translation key.</param>
/// <param name="Culture">The language.</param>
/// <param name="Value">The value shown: the store's, or else the read-only default; <c>null</c> when there was none.</param>
public record ExpectedValueDto(string Key, string Culture, string? Value);
