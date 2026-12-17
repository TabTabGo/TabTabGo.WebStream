# TabTabGo.WebStream.MessageStorage

Stores the open connections of users, so any instance can find them, and optionally every pushed message and its recipients. The abstractions and logic; the EF Core store is `TabTabGo.WebStream.MessageStorage.EFCore`.

Part of [TabTabGo.WebStream](https://github.com/TabTabGo/TabTabGo.WebStream). Setup, upgrade table and the security checklist are in the
repository README.

## Install

```
dotnet add package TabTabGo.WebStream.MessageStorage
```

## Setup

```csharp
services.AddWebStream(section)
    .AddMessageStorage(o => o.PersistMessages = true)
    .UseEntityFrameworkCore<AppDbContext>();     // from the EFCore package
```

## Settings

`WebStream:MessageStorage`, `MessageStorageOptions`:

| Setting | Default | Meaning |
|---|---|---|
| `PersistMessages` | `false` | stores every pushed message and its recipients **before** the delivery targets run. Connections are always stored |

## Public API

| Member | What it does |
|---|---|
| `AddMessageStorage(...)` | registers the connection manager, the user-connections source and the message persister |
| `IUserConnectionRepository`, `IMessageRepository`, `IUserStreamStorageMessageRepository` | the repositories a store implements |
| `IUserConnectionMaintenance.PurgeConnectionsAsync(updatedBefore, ct)` | deletes connections not updated since the cut-off in one set-based statement and returns the number of rows |
| `IMessageStorageUnitOfWork` | the save port of this package, bound to the store's context |

## Testing with it

The unit tests use fakes of the repositories; the EF Core package tests the real mapping on SQLite in memory.

## Limitations

- **Purge stale connections.** A disconnect can be lost, so run `PurgeConnectionsAsync` on a schedule. Re-registering stamps `UpdatedDate`, so set the
  cut-off **above the longest connection lifetime** you allow (for SignalR, bound it with the token lifetime and `CloseOnAuthenticationExpiration`).
- **N recipients means N lookups.** A push to N users reads the stored connections of each user once; messages and connections grow with traffic,
  so decide a retention for the tables.
- Persisting a message is part of the push: it runs as an origin step, once, where the push is made.
