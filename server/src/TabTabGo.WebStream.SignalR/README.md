# TabTabGo.WebStream.SignalR

The SignalR transport: the hub, the SignalR delivery target and the SignalR connection manager. Optional: a host without it references no SignalR package.

Part of [TabTabGo.WebStream](https://github.com/TabTabGo/TabTabGo.WebStream). Setup, upgrade table and the security checklist are in the
repository README.

## Install

```
dotnet add package TabTabGo.WebStream.SignalR
```

## Setup

```csharp
services.AddWebStream(configuration.GetSection("WebStream")).AddSignalR<Guid, Guid>(hub => hub.AuthorizationPolicy = "WebStream");
app.UseAuthentication();
app.UseAuthorization();
app.MapWebStreamHub<Guid, Guid>("api/v1/web-stream-hub");
```

`TUserKey` and `TTenantKey` are the key types of the host `ISecurityService<TUserKey, TTenantKey>`. The hub is mapped with
`RequireAuthorization`; mapping it without authorization middleware fails.

## Settings

`WebStream:Hub`, `WebStreamHubOptions`:

| Setting | Default | Meaning |
|---|---|---|
| `AllowAnonymous` | `false` | lets a connection without a user connect; it is never stored and every event it sends is rejected |
| `AuthorizationPolicy` | `null` | policy of the mapped hub; `null` means the default policy |
| `MaxReceiveMessageBytes` | `32768` | the largest message a client may send. **It applies to this hub only**; set it with margin for your largest event |
| `CaptureConnectionMetadata` | `false` | stores `Host`, `UserAgent` and `RemoteIp` with the connection. They are **personal data**; decide a retention. `RemoteIp` follows the host forwarded-headers middleware; raw forwarded headers are never stored |
| `SendHandshake` | `false` | sends `HandShake` to a client on connect and reconnect |

## Public API

| Member | What it does |
|---|---|
| `AddSignalR<TUser, TTenant>(...)` | registers SignalR, the delivery target, the connection manager and the hub size limit |
| `MapWebStreamHub<TUser, TTenant>(path)` | maps `WebStreamHub<,>`, fail-closed |
| `WebStreamHub<TUser, TTenant>` | the hub; clients call `ClientEvent`, which goes through `IWebStreamInbound` |
| `WebStreamHubOptions` | the settings above |

SignalR keeps its native connection ids; they are never prefixed.

## Testing with it

`test/TabTabGo.WebStream.SignalR.Tests` runs the hub on a TestServer with the SignalR client over WebSockets, server-sent events and
long polling.

## Limitations

- The hub **reads the user from the current `HttpContext`**: the host `ISecurityService` must read it from `IHttpContextAccessor`.
  On long polling and server-sent events the package makes the connect request current around every hub call.
- Self-hosted SignalR keeps connections in one process: with more than one instance add `TabTabGo.WebStream.AMQP`, or use Azure SignalR
  Service (and then do **not** add the AMQP redirect).
