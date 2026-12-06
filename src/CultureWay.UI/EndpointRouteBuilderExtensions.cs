using Kododo.CultureWay.UI.API.AddCulture;
using Kododo.CultureWay.UI.API.ApplyImport;
using Kododo.CultureWay.UI.API.DeleteCulture;
using Kododo.CultureWay.UI.API.PreviewImport;
using Kododo.CultureWay.UI.API.SetDefaultCulture;
using Kododo.Reiho.AspNetCore.API;
using Kododo.Way.Shell;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Localization;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Kododo.CultureWay.UI;

/// <summary>
/// Extension methods for mounting the CultureWay translation editor in the ASP.NET Core middleware pipeline.
/// </summary>
public static class EndpointRouteBuilderExtensions
{
    /// <summary>The editor as a Way.Shell module: <c>SPA/dist</c> is built with the wayModule() preset.</summary>
    internal static readonly WayModule Module =
        new("translations", "Translations", typeof(EndpointRouteBuilderExtensions).Assembly, "SPA/dist")
        {
            Icon = "translate",
            Names = new Dictionary<string, string> { ["pl"] = "Tłumaczenia" },
        };

    extension(IEndpointRouteBuilder endpoints)
    {
        /// <summary>
        /// Mounts the CultureWay translation editor and its API at the specified path, in Way.Shell.
        /// </summary>
        /// <param name="path">
        /// The base path for the CultureWay UI. Defaults to <c>/translations</c>.
        /// The API is available at <c>{path}/api</c> and the SPA at <c>{path}</c>.
        /// </param>
        /// <returns>
        /// A <see cref="RouteGroupBuilder"/> that can be used to apply additional
        /// middleware such as authentication or authorization policies.
        /// Outside the Development environment the editor and its API answer <c>403</c> until authorization is
        /// required here, anonymous access is allowed explicitly (<c>AllowAnonymous()</c>) or
        /// <c>ShellOptions.AllowAnonymous</c> is set.
        /// </returns>
        /// <remarks>
        /// Call this after <see cref="HostExtensions.InitializeCultureWayAsync"/> so that any
        /// supported cultures persisted by the store in a previous run are synced into
        /// ASP.NET Core's <see cref="RequestLocalizationOptions"/> (if configured) before the
        /// app starts serving requests.
        /// </remarks>
        /// <exception cref="InvalidOperationException"><c>AddEditor()</c> was not called in <c>AddCultureWay</c>.</exception>
        /// <example>
        /// <code>
        /// app.UseCultureWay("/translations").RequireAuthorization("Admin");
        /// </code>
        /// </example>
        public RouteGroupBuilder UseCultureWay(string path = "/translations")
        {
            if (endpoints.ServiceProvider.GetService<EditorOptions>() is null)
                throw new InvalidOperationException(
                    "The CultureWay editor is not registered. Call x.AddEditor() in services.AddCultureWay(x => ...) before UseCultureWay().");

            var group = endpoints.MapWay(Module, path);
            group.MapApi();

            var cultureWayOptions = endpoints.ServiceProvider.GetService<CultureWayOptions>();
            var requestLocalizationOptions = endpoints.ServiceProvider.GetService<IOptions<RequestLocalizationOptions>>();
            if (cultureWayOptions is not null && requestLocalizationOptions is not null)
                RequestLocalizationSync.Sync(requestLocalizationOptions.Value, cultureWayOptions.SupportedCultures);

            return group;
        }

        private void MapApi()
        {
            var requests = endpoints.MapGroup("/api").MapRequests(typeof(EndpointRouteBuilderExtensions).Assembly);

            requests.For<AddCulture>().AddEndpointFilter(RequireCultureManagement);
            requests.For<DeleteCulture>().AddEndpointFilter(RequireCultureManagement);
            requests.For<SetDefaultCulture>().AddEndpointFilter(RequireCultureManagement);
            requests.For<PreviewImport>().AddEndpointFilter(RequireImport);
            requests.For<ApplyImport>().AddEndpointFilter(RequireImport);
        }
    }

    private static ValueTask<object?> RequireCultureManagement(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
        => Require(context, next, (options, http) => options.AllowsCultureManagement(http));

    private static ValueTask<object?> RequireImport(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
        => Require(context, next, (options, http) => options.AllowsImport(http));

    private static ValueTask<object?> Require(
        EndpointFilterInvocationContext context,
        EndpointFilterDelegate next,
        Func<EditorOptions, HttpContext, bool> allows)
    {
        var http = context.HttpContext;
        return allows(http.RequestServices.GetRequiredService<EditorOptions>(), http)
            ? next(context)
            : ValueTask.FromResult<object?>(Results.StatusCode(StatusCodes.Status403Forbidden));
    }
}
