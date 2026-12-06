using Kododo.CultureWay.Core.Store;
using Kododo.CultureWay.Localization;
using Kododo.CultureWay.UI.DTO;
using Kododo.CultureWay.UI.ImportExport;
using Kododo.Reiho.AspNetCore.API;

namespace Kododo.CultureWay.UI.API.ApplyImport;

internal sealed class ApplyImportHandler(
    ImportPlanner planner,
    IStore store,
    TranslationCache cache,
    EditorWriteLock writeLock) : IRequestHandler<ApplyImport, ImportResultDto>
{
    public async Task<ImportResultDto> HandleAsync(ApplyImport request, CancellationToken cancellationToken)
    {
        var input = new ImportInput(request.FileName, request.ContentBase64, request.Culture, request.OnlyMissing);
        // The file is parsed before the lock, so a large one does not hold up the other editors.
        var file = planner.Read(input);
        if (file.Read.Error is not null)
            return new ImportResultDto(file.Read.Error, 0, 0);

        using var _ = await writeLock.EnterAsync(cancellationToken);
        var plan = await planner.PlanAsync(input, file, cancellationToken);
        if (plan.Error is not null)
            return new ImportResultDto(plan.Error, 0, 0);

        if (plan.Changes.Count > 0)
        {
            // One call, so a store that records history sees the whole import as one change.
            // Values equal to the read-only default delete the store's value, as in the editor.
            await store.SaveAsync(plan.ToTranslations(), plan.ToDelete(), cancellationToken);
            cache.Load(await store.GetAllAsync(CancellationToken.None));
        }

        var added = plan.Changes.Count(c => c.OldValue is null);
        return new ImportResultDto(null, added, plan.Changes.Count - added);
    }
}
