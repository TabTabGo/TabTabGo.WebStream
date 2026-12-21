# TabTabGo.WebStream.Notification.API

The minimal-API routes of the notification inbox. The user and the tenant come only from the host `ISecurityService`, never from the route or query.

Part of [TabTabGo.WebStream](https://github.com/TabTabGo/TabTabGo.WebStream). Setup, upgrade table and the security checklist are in the
repository README.

## Install

```
dotnet add package TabTabGo.WebStream.Notification.API
```

## Setup

```csharp
app.UseAuthentication();
app.UseAuthorization();
app.MapGroup("api/v1").MapNotificationsEndPoints<Guid, Guid>();
```

## Settings

`NotificationOptions.AuthorizationPolicy` and `MaxPageSize` of `TabTabGo.WebStream.Notification`.

## Public API

| Member | What it does |
|---|---|
| `GET notifications` | filters (`q`, `status`, `eventsNames`, date ranges) and paging (`page`, `pageSize`, `orderBy`, `orderDirection`); `PageList<NotificationMessageDto>`; 200, 400, 401 |
| `GET notifications/{id}` | one notification of the caller; 200, 401, 404 |
| `POST notifications/{id}/read` | marks it read; repeating it keeps the first read time; 200, 401, 404 |
| `POST notifications/read` | marks all read; 204 |
| `POST notifications/read/all` | the same, answers 200 (kept for clients of the earlier route) |

An invalid argument is a 400 with `{ "message", "code" }`; a missing or foreign notification is a 404 (no difference between "not yours" and "not there").
Writes run in a transaction through `INotificationUnitOfWork` and roll back on a 404 or an exception.

## Testing with it

Run the routes on a TestServer with a test authentication scheme and SQLite, as `test/TabTabGo.WebStream.Notification.API.Tests` does.

## Limitations

- No OpenAPI metadata is emitted; add it in the host if you need it.
- Page size is capped by `MaxPageSize`; the sort keys are a fixed list: `NotifiedDateTime`, `ReadDateTime`, `Status`, `EventName`, `CreatedDate`. A bad request answers 400 `{ "message", "code" }`.
