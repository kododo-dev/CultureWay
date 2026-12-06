using Kododo.CultureWay.Core.Model;

namespace Kododo.CultureWay.Core.Store;

/// <summary>
/// An optional read-only translation source (e.g. .resx resource files) that CultureWay can override.
/// Register implementations in DI to have them surfaced in the translation editor UI and used by
/// <c>IStringLocalizer</c> for the pairs the store has no value for.
/// Keys from this source cannot be deleted, only overridden or reset to their default value.
/// </summary>
/// <remarks>
/// The editor reads the source on every request. <c>IStringLocalizer</c> uses a copy read by
/// <c>InitializeCultureWayAsync</c>, and read again only when a language is added or deleted in the editor;
/// restart the app to pick up other changes. An exception thrown by the source while
/// <c>InitializeCultureWayAsync</c> runs stops the startup.
/// </remarks>
public interface IReadOnlySource
{
    /// <summary>
    /// Returns all baseline translations provided by this source, each under the language it belongs to. A language
    /// without a value of its own falls back to its parent languages and then to the default language, so a source
    /// should not copy the value of one language to another.
    /// </summary>
    Task<IReadOnlyList<Translation>> GetDefaultsAsync(CancellationToken cancellationToken = default);
}
