# TabTabGo.WebStream.Notification

The notification inbox: send a notification to users (stored, then pushed on the `SendNotification` event), list and search a users notifications, mark one or all as read.

Part of [TabTabGo.WebStream](https://github.com/TabTabGo/TabTabGo.WebStream). Setup, upgrade table and the security checklist are in the
repository README.

## Install

```
dotnet add package TabTabGo.WebStream.Notification
```

## Setup

```csharp
services.AddWebStream(section).AddNotifications(o => o.MaxPageSize = 50).UseEntityFrameworkCore<AppDbContext>();

await sendNotification.SendNotification(UserIdData.From(userId, tenantId), new { Text = "Hello" }, ct);
```

The notification is saved once (one save) and then pushed to the distinct recipients, so a client never receives an id that was not stored.

## Settings

`WebStream:Notifications`, `NotificationOptions`:

| Setting | Default | Meaning |
|---|---|---|
| `MaxPageSize` | `100` | the largest page; a larger request is clamped |
| `DefaultPageSize` | `20` | used when the request names none |
| `AuthorizationPolicy` | `null` | policy of the routes in `TabTabGo.WebStream.Notification.API`; `null` means the default policy |

## Public API

| Member | What it does |
|---|---|
| `AddNotifications(...)` | registers `INotificationServices<UserIdData>` and `ISendNotification` |
| `ISendNotification` | stores a notification for one or more users and pushes it |
| `INotificationServices<UserIdData>` | `GetUserNotifications` (filters, paging, a fixed list of sort keys), `ReadNotification` (idempotent; the caller saves), `ReadAllNotifications` |
| `INotificationUnitOfWork` | the save and transaction port of this package, bound to the store's context |
| `NotificationMessageDto` | what the API and the push show a client |

## Testing with it

Fake `INotificationUserRepository` and `INotificationUnitOfWork`; the EFCore and API packages have SQLite and TestServer tests.

## Limitations

- An unknown `orderBy`, or a page that does not exist, throws `NotificationRequestException` (an `ArgumentException`; the API answers 400 with its message). The sort keys are `NotifiedDateTime`, `ReadDateTime`, `Status`, `EventName` and `CreatedDate` (the same as `NotifiedDateTime`: it is the `createdDate` the DTO returns).
- `ReadNotification` keeps the first read time when it is called again.
- The clock is the injected `TimeProvider`.
