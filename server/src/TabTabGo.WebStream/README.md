# TabTabGo.WebStream

The core of WebStream: the setup builder, the push pipeline, the client-event gate and the ports every package implements. It has no transport and no storage.

Part of [TabTabGo.WebStream](https://github.com/TabTabGo/TabTabGo.WebStream). Setup, upgrade table and the security checklist are in the
repository README.

## Install

```
dotnet add package TabTabGo.WebStream
```

## Setup

```csharp
var webStream = services.AddWebStream(configuration.GetSection("WebStream"));   // or AddWebStream(o => o.LogPushes = true)
webStream.AddPushEvent<MyTarget>();              // a delivery target
webStream.AddOriginPushEvent<MyStep>();          // runs once, where the push is made, before delivery
webStream.AddEventHandler<ChatHandler>("chat.message");   // client -> server events
```

`AddWebStream` is safe to call twice. A host that registers no delivery target (and no transport package) fails at start, because a
push would reach nobody.

## Settings

`WebStream` section, `WebStreamOptions`:

| Setting | Default | Meaning |
|---|---|---|
| `LogPushes` | `false` | logs each push at **Debug** (event name and target count). With the default Information minimum nothing shows: enable Debug for the category `TabTabGo.WebStream.Push` |
| `LogReceivedEvents` | `false` | logs each client event at Debug (category `TabTabGo.WebStream.Receive`) |
| `LogPayloads` | `false` | adds the payload to those lines; it can hold personal data |
| `ClientEvents:AllowedEvents` | `null` | event names a client may send (ordinal). `null` and an empty list both mean **no restriction**. To accept no client events, register no handler |
| `ClientEvents:MaxEventNameLength` | `128` | 1 to 1024 |

Telemetry: the `ActivitySource` and `Meter` are named `TabTabGo.WebStream`. `webstream.connection.active` is **approximate**: it is per
process, starts at zero on a restart and counts connects minus disconnects, so alert on its rate of change.

## Public API

| Member | What it does |
|---|---|
| `AddWebStream(...)`, `IWebStreamBuilder` | the entry point; each package extends the builder |
| `AddPushEvent<T>()`, `AddOriginPushEvent<T>()` | a delivery target; a step that runs once at the origin |
| `AddConnectionManager<T>()`, `AddUserConnections<T>()` | add a connection manager / a source of user connections (composites in registration order) |
| `AddEventHandler<T>()`, `(eventName)`, `(match)` | handlers for client events, awaited in registration order |
| `IPushEvent`, `ILocalPushEvent` | push to connections or users; the local one runs the delivery targets only |
| `IReceiveEvent` | what a handler implements |
| `IWebStreamInbound` | what a transport calls for connect, disconnect and client events |
| `UserIdData`, `WebStreamMessage`, `WebStreamConnection` | the keys and messages; `UserIdData` has value equality and a null tenant is `""` |

## Testing with it

Resolve `IPushEvent` in a test and register `AddPushEvent<RecordingTarget>()`; a failing target does not stop the others, and after all ran
the failure is rethrown (several as an `AggregateException`). An explicit `Guid.Empty` message id is replaced by a new id.

## Limitations

No transport, no storage. The default pipeline never persists anything.
