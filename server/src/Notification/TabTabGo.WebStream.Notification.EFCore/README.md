# TabTabGo.WebStream.Notification.EFCore

The EF Core store of `TabTabGo.WebStream.Notification`, over your own `DbContext`.

Part of [TabTabGo.WebStream](https://github.com/TabTabGo/TabTabGo.WebStream). Setup, upgrade table and the security checklist are in the
repository README.

## Install

```
dotnet add package TabTabGo.WebStream.Notification.EFCore
```

## Setup

```csharp
services.AddWebStream(section).AddNotifications().UseEntityFrameworkCore<AppDbContext>();

// AppDbContext
protected override void OnModelCreating(ModelBuilder modelBuilder) => modelBuilder.ApplyWebStreamNotifications();
```

## Settings

None of its own; see `TabTabGo.WebStream.Notification`.

## Public API

| Member | What it does |
|---|---|
| `UseEntityFrameworkCore<TContext>()` | registers the two repositories and `INotificationUnitOfWork` over `TContext` |
| `ModelBuilder.ApplyWebStreamNotifications()` | maps the notification tables |

## Testing with it

SQLite in memory with `EnsureCreated`; no migration is involved.

## Limitations

- **The migration is the host's.** The library ships none; generate your own after adding `ApplyWebStreamNotifications()`.
- **Inside a host transaction** (one already open on the context), the unit of work joins it: it saves, and the host that opened the transaction commits or
  rolls it back. After the host rolls back, it must not save the context again: the rolled-back changes are still tracked and would be written outside the transaction.
- Every read and write is scoped by tenant and user inside the repositories.
- `ReadAll` marks the unread rows of the caller in one set-based update.
