# TabTabGo.WebStream

Real-time delivery for ASP.NET Core hosts: one push call reaches every connection of a user, whichever transport the connection
uses, on any number of instances. Connections and messages can be stored, notifications are kept in a per-user inbox with
read/unread state, and the inbox has its own HTTP routes. SignalR is the transport that ships today; it is optional, and the
core has a contract for other transports.

## Packages

| Package | Purpose |
|---|---|
| `TabTabGo.WebStream` | The core: the builder, the push pipeline, the client-event gate and the ports. No transport, no storage. |
| `TabTabGo.WebStream.SignalR` | The SignalR transport (optional): the hub, the SignalR delivery target and connection manager. |
| `TabTabGo.WebStream.MessageStorage` | Stores the open connections of users and, when asked, every pushed message. |
| `TabTabGo.WebStream.MessageStorage.EFCore` | The EF Core store of the message storage, over the host `DbContext`. |
| `TabTabGo.WebStream.Notification` | The notification inbox: send, store, search, mark as read. |
| `TabTabGo.WebStream.Notification.EFCore` | The EF Core store of the notification inbox, over the host `DbContext`. |
| `TabTabGo.WebStream.Notification.API` | The minimal-API routes of the notification inbox. |
| `TabTabGo.WebStream.AMQP` | Forwards a push to the other instances over AMQP 1.0 (RabbitMQ, Azure Service Bus, any AMQP 1.0 broker). |

Reference only what the host uses. Only `TabTabGo.WebStream.SignalR` depends on SignalR.

## Release lines

| Line | Target | Core it needs | Status |
|---|---|---|---|
| 8.0 | net8.0 | `TabTabGo.Core` / `TabTabGo.Data.EF` `[8.1.0, 9.0.0)`, EF Core 8 | the bridge line, first release of the new setup |
| 10.0 | net10.0 | `TabTabGo.Core` / `TabTabGo.Data.EF` `[10.0.1, 11.0.0)`, EF Core 10 | LTS, same API as 8.0 |
| 11.0 | net11.0 | Core 11 | STS, same API as 10.0 |

**Upgrading from 8.0 to 10.0.** 10.0.0 changes nullable annotations only: `string?` for `CreatedBy` / `UpdatedBy` on the five entities and
`IDictionary<string, object?>` for `ExtraProperties` on the entities and on `NotificationMessageDto`. It is not a binary break and there is no
schema change; a nullable-enabled consumer may see CS8619 or CS8600 where it assigned or read these members.

**Upgrading from 10.0.0.** 10.0.1 requires `TabTabGo.Core` 10.0.1 or later (it was 10.0.0), which contains security fixes. WebStream's API and
behaviour do not change. If you reference `TabTabGo.Core` or `TabTabGo.Data.EF` directly, raise them to 10.0.1 or later as well; otherwise restore
stops with NU1605 (package downgrade). Read the TabTabGo.Core 10.0.1 release notes: https://github.com/TabTabGo/TabTabGo.Core/releases/tag/v10.0.1

A tag `vMAJOR.MINOR.PATCH` releases from a branch `releases/vMAJOR.MINOR.x/*`. The major equals the target framework major.

## Getting started

Register the core, then one call per package. `AddWebStream` returns a builder; each package adds its own methods to it.
The sample in `server/samples/TabTabGo.WebStream.Sample` runs this on SQLite:

```csharp
var webStream = builder.Services.AddWebStream(builder.Configuration.GetSection("WebStream"));
webStream.AddMessageStorage().UseEntityFrameworkCore<SampleDbContext>();
webStream.AddSignalR<Guid, Guid>(hub => hub.SendHandshake = true);
webStream.AddEventHandler<SampleChatHandler>("chat");
webStream.AddNotifications().UseEntityFrameworkCore<SampleDbContext>();

app.UseAuthentication();
app.UseAuthorization();
app.MapWebStreamHub<Guid, Guid>("api/v1/web-stream-hub");
app.MapGroup("api/v1").MapNotificationsEndPoints<Guid, Guid>();
```

The host owns its `DbContext`. Add the WebStream tables to its model, and generate the host's own migration for them
(the library ships none):

```csharp
protected override void OnModelCreating(ModelBuilder modelBuilder) =>
    modelBuilder.ApplyWebStreamMessageStorage().ApplyWebStreamNotifications();
```

Settings come from the `WebStream` configuration section (each package reads its own sub-section) and then from code; code wins.
Secrets (the AMQP password and shared secret) come from a secret store, for example `WebStream__Amqp__Password`.

```json
"WebStream": {
  "LogPushes": false,
  "ClientEvents": { "AllowedEvents": [ "chat.message" ], "MaxEventNameLength": 128 },
  "Hub": { "MaxReceiveMessageBytes": 32768 },
  "MessageStorage": { "PersistMessages": false },
  "Notifications": { "MaxPageSize": 100 },
  "Amqp": { "Host": "broker.internal", "Port": 5671, "UserName": "webstream", "PublishAddress": "/exchanges/webstream.redirect",
            "ConsumeAddress": "/queues/webstream.{InstanceId}", "InstanceId": "api-01" }
}
```

## Upgrading from 0.1.x

The 0.1.x setup types are removed (a clean break at 8.0.0); there are no obsolete adapters. Each old call maps to one new call.

| 0.1.x | 8.0.0 |
|---|---|
| `AddWebStream(b => ...)`, `SetupWebStream` | `services.AddWebStream(section)` and chain the package methods |
| `SetupEventHandlers`, `UseEventHandler<T>`, first-pass / all-pass handler trees | `AddEventHandler<T>()`, `AddEventHandler<T>("event")`, `AddEventHandler<T>(message => ...)`; one routing handler per case |
| `SetupIConnectionManager` | `AddConnectionManager<T>()` |
| `SetupIPushEvent` | `AddPushEvent<T>()` (delivery target) or `AddOriginPushEvent<T>()` (runs once where the push is made) |
| `AddSignalR<,>` on the inner builders | `AddSignalR<TUser, TTenant>()` on the builder, and `MapWebStreamHub<TUser, TTenant>(path)` |
| `LogAllOutMessages()` | `LogPushes = true` **and** Debug enabled for the category `TabTabGo.WebStream.Push` |
| `LogAllRecevedMessages()` | `LogReceivedEvents = true` and Debug for `TabTabGo.WebStream.Receive` |
| `AddConnectionToStorage` | `AddMessageStorage().UseEntityFrameworkCore<TContext>()` |
| `AddPushToStorage`, `PushToStorageOnSuccess` | `AddMessageStorage(o => o.PersistMessages = true)`; a message is stored before delivery |
| `UseEFCore`, `UseEfCore` | `UseEntityFrameworkCore<TContext>()` (your context type, not `DbContext`) |
| `AddNotificationServices` | `AddNotifications().UseEntityFrameworkCore<TContext>()` |
| `AddAMPQRedirect`, `Add_TTG_AMPQ_RedirectedEventsConsumer` | `AddAmqpRedirect()`; the consumer is a hosted service started with the host |
| `NullPushEvent`, `NullReceiveEvent`, `CompositePushEvent`, `ConnectionManager`, `UserConnections`, ... | internal; resolve `IPushEvent`, `IReceiveEvent`, `IConnectionManager`, `IUserConnections` |

Behaviour that changes with the version:

- The hub requires an authenticated user unless `Hub:AllowAnonymous` is set. An anonymous connection is refused (401).
- Event handlers are awaited and run in registration order. A handler exception reaches the caller as a generic `HubException`.
- A failing delivery target no longer stops the others. After all ran, one failure is rethrown as is, several as an `AggregateException`.
- `UserIdData` has value equality and a null tenant becomes the empty string.
- Push and receive logging is at Debug and holds no payload unless `LogPayloads` is set.
- Notification routes need authorization (401, not 403), a page is at most 100 rows, and `orderBy` is a fixed list (400 otherwise). Every date-time in a notification is UTC and ends with `Z`.
- `POST notifications/read` is new; `POST notifications/read/all` stays as an alias.
- Notification.API no longer references Swashbuckle or `Microsoft.AspNetCore.OpenApi`; reference them in the host if you use them.
- Storage and notifications save through their own ports over your context type; the host `IUnitOfWork` is not used.
- Persisting messages changes the table mapping: generate your own migration (the host owns it).
- Connection metadata (`Host`, `UserAgent`, `RemoteIp`) is stored only when `Hub:CaptureConnectionMetadata` is set.

## Transports

SignalR is optional. The core has two jobs for a transport: deliver a push to its own connections, and report what happens on them.

**Running without SignalR.** Reference no SignalR package and register your own delivery target:

```csharp
builder.Services.AddWebStream(builder.Configuration.GetSection("WebStream"))
    .AddPushEvent<MyTransportTarget>()
    .AddMessageStorage().UseEntityFrameworkCore<AppDbContext>()
    .AddNotifications().UseEntityFrameworkCore<AppDbContext>();
```

The core refuses to start when no delivery target is registered, because a push would reach nobody.

**Azure SignalR Service.** No WebStream code is needed. Reference `Microsoft.Azure.SignalR` in the host and call
`builder.Services.AddSignalR().AddAzureSignalR()` next to `.AddSignalR<TUser, TTenant>()` (the order does not matter). The service
reaches any connection from any instance, so **never combine it with `AddAmqpRedirect()`**: the push would be delivered twice.

**AMQP redirect and transports**

| Transport on the host | Connections reachable from | AMQP redirect | Why |
|---|---|---|---|
| Self-hosted SignalR | the instance that holds them | required for more than one instance | a push made on instance A must reach connections on B |
| SignalR with Azure SignalR Service | any instance | do not add | the service already routes; a forwarded push would be delivered twice |
| A service-wide transport (a later minor) | any instance | not needed | such a target runs once at the origin and is not run again for a forwarded push |

**Writing a transport.** One package per provider, the only one that imports the provider SDK.

1. Register a delivery target with `AddPushEvent<T>()` that implements the four `IPushEvent` shapes.
2. Report every connection once, through `IWebStreamInbound`: `ConnectedAsync`, `DisconnectedAsync` and `ReceivedAsync` for client events.
   Never call `IReceiveEvent` yourself; the inbound port applies the event gate first.
3. Connection ids are unique across transports. SignalR keeps its native ids; every other transport uses `"{scheme}:{nativeId}"`,
   and a target skips ids that are not its own.
4. Take the user from `ISecurityService<TUser, TTenant>` on an authenticated request. Verify a webhook caller before reading any field.
5. Set a timeout, one retry layer and a concurrency limit on provider calls. Test with an in-memory fake of the SDK seam, never a live cloud.

## Security checklist

- The hub is fail-closed: it needs authorization, aborts a connection that has no user, and the inbound port never stores an
  anonymous connection. `Hub:AllowAnonymous` is an explicit opt-out.
- Browsers cannot send headers on WebSockets, so SignalR clients pass the token as `?access_token=`. Configure the host to read it
  there, and keep that value out of request logs.
- Set `Hub:MaxReceiveMessageBytes` with margin: it is the limit of the one hub, not a global one.
- Restrict client events with `ClientEvents:AllowedEvents` (null or empty means any name) and keep `MaxEventNameLength` small.
- `EnableDetailedErrors` stays off in production.
- Push logging is off by default and holds no payload; `LogPayloads` can put personal data in your logs.
- Put a broker ACL on the AMQP `PublishAddress`. `Amqp:SharedSecret` is required outside Development: every body is signed and a message older than 5 minutes is refused.

## Protocol

The hub speaks the SignalR JSON hub protocol v1 (MessagePack is not offered). Tested clients, over WebSockets and long polling:

- `Microsoft.AspNetCore.SignalR.Client` 10.0.16 (.NET; `TabTabGo.WebStream.IntegrationTests` runs the sample against it);
- `@microsoft/signalr` 8.0.29, 9.0.19, 10.0.11 and 11.0.0 (browser, Chromium; QA run against the sample).

Other clients that speak protocol v1 are expected to work; a version is listed here only once it has been run.

| Direction | Name | Arguments |
|---|---|---|
| client to server | `ClientEvent` | `{ eventName: string (1..128), data: any JSON }`; needs an authenticated connection; a rejected event raises `HubException` |
| server to client | `HandShake` | text; sent on connect and reconnect when `Hub:SendHandshake` is set; informational |
| server to client | the event name of each `WebStreamMessage` | the pushed data |
| server to client | `SendNotification` | `NotificationMessageDto`; the same id is returned by `GET notifications/{id}` |

The AMQP body is UTF-8 JSON. Version 2 (written from 8.0.0, System.Text.Json) is
`{ "v": 2, "origin": "<InstanceId>", "sentAt": "<UTC>", "connectionIds"?: [], "users"?: [{ "tenantId", "userId" }], "message": { "id", "eventName", "data" } }`,
with the W3C `traceparent` / `tracestate` and the `ws-sig` HMAC as application properties. The consumer still reads version 1.

## Operating notes

- **Push logging is at Debug.** With the default Information minimum, `LogPushes = true` shows nothing. Enable Debug for the category
  `TabTabGo.WebStream.Push` (the sample's `appsettings.json` does).
- **Persisting a message saves the shared `TContext`.** The store writes through your context, so a pending change of the host in
  the same scope is saved with it.
- **Purge stale connections.** A `disconnect` can be lost. Run `IUserConnectionMaintenance.PurgeConnectionsAsync(updatedBefore)` on a
  schedule, with a cut-off above the longest connection lifetime you allow (re-registering stamps `UpdatedDate`); it deletes in one
  set-based statement and returns the number of rows.
- **N recipients means N lookups.** A push to N users reads the stored connections of each user.
- **The hub reads the user from the current `HttpContext`.** The host `ISecurityService` must read it from `IHttpContextAccessor`; on long polling and
  server-sent events the hub makes the connect request current around every hub call.
- **`CaptureConnectionMetadata` is off.** When on, the IP address and user agent are personal data held while the connection is open
  (and until the purge when a disconnect is lost): decide a retention for them.
- **A new connection can miss a push made right away.** SignalR answers the handshake before the hub runs `OnConnectedAsync`, so a push sent
  immediately after the client's `StartAsync` can reach the user before the connection is reported and stored. Whatever must not be missed goes
  through the notification inbox, which the client reads after it connects. A client that needs a ready signal enables `WebStream:Hub:SendHandshake`
  and registers message storage before `AddSignalR`: connection managers run in registration order, so the `HandShake` is sent after the
  connection row is stored.
- **The AMQP broker topology and ACL are the host's.** The library validates options and logs the addresses; it creates nothing. Forwarding is best effort: when the broker is down the push still runs locally, and `webstream.amqp.publish.count` with outcome `failure` is the alert.

## Observability

The `ActivitySource` and the `Meter` are both named `TabTabGo.WebStream` (plain strings: subscribe with `AddSource("TabTabGo.WebStream")`
and `AddMeter("TabTabGo.WebStream")`).

| Instrument | Meaning |
|---|---|
| `webstream.push.count` | pushes, by outcome |
| `webstream.client_event.count` | client events, by outcome (`handled`, `ignored`, `rejected`) |
| `webstream.connection.active` | connections open, by transport. **Approximate**: per process, zero at start, so alert on its rate of change |
| `webstream.amqp.publish.count`, `webstream.amqp.consume.count`, `webstream.amqp.consume.last_success` | the AMQP redirect |

Connect, disconnect and rejection of any transport are logged once at Information with the transport, connection id, user id and tenant id.

## Building and releasing

```
dotnet build server/TabTabGo.WebStream.sln -c Release -warnaserror
rm -rf coverage                                # the gate counts reports: a second run into the same folder finds 18
dotnet test --solution server/TabTabGo.WebStream.sln -c Release --coverlet --coverlet-output-format cobertura --results-directory coverage
python3 scripts/coverage-gate.py coverage
```

`ci.yml` builds and tests on Linux and Windows, enforces the coverage gate (line 85, branch 75), scans for vulnerable and deprecated
packages and for secrets, and packs without publishing; on a release branch it also fails when a package is behind its latest stable version without a documented `PinReason` (`scripts/release_verify.py outdated`); `scripts/apicompat.py` checks every assembly against the previous release of its line (a patch may neither add nor remove public API). `release.yml` runs only
for a stable tag: it checks the tag, builds, tests and packs the tagged commit, and publishes to nuget.org with trusted publishing
after a reviewer approves the `nuget-stable` environment. There is no API key.

## License

MIT
