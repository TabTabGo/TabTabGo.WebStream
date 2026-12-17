# TabTabGo.WebStream.MessageStorage.EFCore

The EF Core store of `TabTabGo.WebStream.MessageStorage`, over your own `DbContext`.

Part of [TabTabGo.WebStream](https://github.com/TabTabGo/TabTabGo.WebStream). Setup, upgrade table and the security checklist are in the
repository README.

## Install

```
dotnet add package TabTabGo.WebStream.MessageStorage.EFCore
```

## Setup

```csharp
services.AddWebStream(section).AddMessageStorage().UseEntityFrameworkCore<AppDbContext>();

// AppDbContext
protected override void OnModelCreating(ModelBuilder modelBuilder) => modelBuilder.ApplyWebStreamMessageStorage();
```

The start-up check fails, naming `ApplyWebStreamMessageStorage()`, when `TContext` is not registered or its model does not map the entities.

## Settings

None of its own; see `TabTabGo.WebStream.MessageStorage`.

## Public API

| Member | What it does |
|---|---|
| `UseEntityFrameworkCore<TContext>()` | registers the three repositories and `IMessageStorageUnitOfWork` over `TContext` |
| `ModelBuilder.ApplyWebStreamMessageStorage()` | maps the entities: `user_connections`, the stored messages and their recipients |

## Testing with it

The tests run on SQLite in memory with `EnsureCreated`; no migration is involved.

## Limitations

- **The migration is the host's.** The library ships none: generate your own migration for the tables after adding `ApplyWebStreamMessageStorage()`.
  Persisting messages changes the mapping against 0.1.x, so existing databases need that migration.
- **Persisting a message saves the shared `TContext`**, so any pending change of the host in the same scope is saved with it.
- A duplicate key on a recipient insert is tolerated, so a retried push does not fail.
