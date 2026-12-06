# Kododo.CultureWay.Core

Core abstractions for CultureWay: `IStore`, `IReadOnlySource` and the `Translation` model.

Reference this package when implementing a custom persistence backend or a read-only translation source.

- `IStore`: persistence. Minimal implementation: `InitializeAsync`, `GetAllAsync`, `SetAsync`, `DeleteAsync`. The runtime-language members have default implementations; override them to persist added languages and the default language. `SaveAsync` calls `DeleteAsync` and `SetAsync` by default; override it to save both in one transaction.
- `IReadOnlySource`: baseline translations (e.g. `.resx`) shown in the editor and used by `IStringLocalizer` when the store has no value. Their keys can be overridden or reset, but not deleted. The editor reads the source on every request, while `IStringLocalizer` uses a copy read at startup by `InitializeCultureWayAsync` and again when a language is added or deleted. An exception thrown by the source during `InitializeCultureWayAsync` stops the startup.

Full documentation: https://github.com/kododo-dev/CultureWay
