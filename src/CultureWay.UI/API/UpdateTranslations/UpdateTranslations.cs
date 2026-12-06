using Kododo.CultureWay.UI.DTO;
using Kododo.Reiho.AspNetCore.API;

namespace Kododo.CultureWay.UI.API.UpdateTranslations;

/// <param name="Translations">Values to write.</param>
/// <param name="KeysToDelete">Pairs to remove from the store.</param>
/// <param name="Expected">
/// The values the editor showed for the changed pairs. When one of them is no longer current, nothing is saved and
/// the request ends with 409. Leave it out to save without the check.
/// </param>
internal record UpdateTranslations(
    TranslationDto[] Translations,
    TranslationKeyDto[] KeysToDelete,
    ExpectedValueDto[]? Expected = null) : IRequest;
