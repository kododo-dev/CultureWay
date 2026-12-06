# Kododo.CultureWay

Runtime localization editor for ASP.NET Core.

Translations are kept in a store and served through the standard `IStringLocalizer` and `IStringLocalizerFactory`. With `Kododo.CultureWay.UI` they are edited in a web UI built into your app and take effect without a restart.

## Quick start

```csharp
builder.Services.AddLocalization(o => o.ResourcesPath = "Resources"); // only if you use .resx

builder.Services.AddCultureWay(x =>
{
    x.Options.SupportedCultures = ["pl", "en", "de"];
    x.Options.DefaultCulture = "pl";
    x.AddEditor();                        // Kododo.CultureWay.UI
    x.UseResources<SharedResources>();    // optional: .resx as a read-only baseline
    x.UsePostgreSQL(connectionString);    // optional: Kododo.CultureWay.PostgreSQL
});

var app = builder.Build();

await app.InitializeCultureWayAsync();

app.UseRequestLocalization();
app.UseCultureWay("/translations").RequireAuthorization("Admin");
```

Without a persistence package, translations are kept in memory and lost on restart.

Outside the Development environment the editor answers `403` until you call `RequireAuthorization(...)`, or `AllowAnonymous()` for a public demo.

Full documentation: https://github.com/kododo-dev/CultureWay
