# TabTabGo.WebStream.AMQP

Forwards a push made on one instance to all the others over AMQP 1.0, so a connection held by another instance is reached. Built on AMQPNetLite; works with RabbitMQ 4, Azure Service Bus and any AMQP 1.0 broker.

Part of [TabTabGo.WebStream](https://github.com/TabTabGo/TabTabGo.WebStream). Setup, upgrade table and the security checklist are in the
repository README.

## Install

```
dotnet add package TabTabGo.WebStream.AMQP
```

## Setup

```csharp
services.AddWebStream(section).AddSignalR<Guid, Guid>().AddAmqpRedirect();
```

Use it with **self-hosted SignalR on more than one instance**. Do not add it next to Azure SignalR Service: the service already routes, and the
push would be delivered twice.

## Settings

`WebStream:Amqp`, `AmqpRedirectOptions`:

| Setting | Default | Meaning |
|---|---|---|
| `Host`, `Port` | `""`, `5671` | the broker |
| `UseTls` | `true` | TLS is required outside Development |
| `UserName`, `Password` | `""` | `Password` is a **secret**: `WebStream__Amqp__Password` from a secret store, never a file in the repository |
| `VirtualHost` | `""` | when the broker uses one |
| `PublishAddress` | required | where every instance publishes (a fan-out exchange or a topic) |
| `ConsumeAddress` | required with `Consume` | this instance's own queue or subscription; `{InstanceId}` is replaced |
| `InstanceId` | required | unique per instance |
| `Consume` | `true` | set to `false` on an instance that only publishes |
| `MaxDeliveryAttempts` | `5` | a failed delivery is released until this count, then rejected |
| `PrefetchCount` | `20` | credit |
| `ReconnectMaxDelay`, `SendTimeout` | 30 s, 10 s | reconnect backoff 1 s up to this; publish timeout |
| `SharedSecret` | none | **secret**; when set, bodies carry an HMAC-SHA256 in `ws-sig` and unsigned ones are refused |

## Public API

| Member | What it does |
|---|---|
| `AddAmqpRedirect(...)` | the publishing origin step, the consuming hosted service and the options validator |
| `AmqpRedirectOptions` | the settings above; `ToString()` hides secrets |

## Testing with it

The tests run an in-process AMQP 1.0 host (`ContainerHost`); no broker or Docker is needed.

## Limitations

- **Topology and ACL are the host's.** One publish address and one queue per instance bound to it: on RabbitMQ a fanout exchange
  (`/exchanges/webstream.redirect`) and a queue per instance; on Azure Service Bus a topic with one subscription per instance. The library
  creates nothing, and **a broker ACL on the publish address is mandatory** (anyone who can publish there can push to your users).
- **Delivery is at least once.** A message is accepted only after local delivery; a malformed body is rejected (dead-lettered when the broker has a
  dead-letter queue); duplicates are dropped by message id within 10 minutes; a message from the same instance is accepted without delivery.
- Wire: version 2 (System.Text.Json) is written; version 1 (Newtonsoft shape of 0.1.x) is still read. The `traceparent` and `tracestate` properties carry the trace.
- A broker that is down never blocks host start: the consumer retries in the background.
