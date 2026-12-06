namespace Kododo.CultureWay.Localization;

/// <summary>Compares (key, culture) pairs: keys exactly, culture names ignoring case.</summary>
internal sealed class TranslationKeyComparer : IEqualityComparer<(string Key, string Culture)>
{
    public static readonly TranslationKeyComparer Instance = new();

    public bool Equals((string Key, string Culture) x, (string Key, string Culture) y) =>
        string.Equals(x.Key, y.Key, StringComparison.Ordinal) &&
        string.Equals(x.Culture, y.Culture, StringComparison.OrdinalIgnoreCase);

    public int GetHashCode((string Key, string Culture) obj) =>
        HashCode.Combine(StringComparer.Ordinal.GetHashCode(obj.Key), StringComparer.OrdinalIgnoreCase.GetHashCode(obj.Culture));
}
