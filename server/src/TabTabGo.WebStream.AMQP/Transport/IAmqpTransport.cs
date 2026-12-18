namespace TabTabGo.WebStream.AMQP.Transport;

/// <summary>A message to publish: the body and its application properties.</summary>
/// <param name="Body">The wire body (JSON).</param>
/// <param name="Properties">Application properties: <c>traceparent</c>, <c>tracestate</c> and <c>ws-sig</c> when present.</param>
internal sealed record OutgoingMessage(byte[] Body, IReadOnlyDictionary<string, string> Properties);

/// <summary>A received message, not yet settled.</summary>
/// <param name="Body">The body, or <c>null</c> when it was not a binary body.</param>
/// <param name="Properties">The application properties as text.</param>
/// <param name="DeliveryCount">How many earlier deliveries failed (the AMQP header delivery-count).</param>
/// <param name="Handle">The transport's own handle for settling this message.</param>
internal sealed record IncomingMessage(byte[]? Body, IReadOnlyDictionary<string, string> Properties, int DeliveryCount, object Handle);

/// <summary>
/// The one seam over the AMQP client library: unit tests substitute it, so they run without a broker. A transport holds one
/// connection per process for publishing and reconnects with backoff.
/// </summary>
internal interface IAmqpTransport : IAsyncDisposable
{
    /// <summary>Publishes to the publish address; fails after the send timeout when the broker cannot be reached.</summary>
    Task SendAsync(OutgoingMessage message, CancellationToken cancellationToken);

    /// <summary>Opens a receiver on this instance's consume address.</summary>
    Task<IAmqpReceiver> OpenReceiverAsync(CancellationToken cancellationToken);
}

/// <summary>A receiver on the consume address.</summary>
internal interface IAmqpReceiver : IAsyncDisposable
{
    /// <summary>Waits for the next message; <c>null</c> when the link was closed.</summary>
    Task<IncomingMessage?> ReceiveAsync(CancellationToken cancellationToken);

    /// <summary>The message was delivered: the broker removes it.</summary>
    void Accept(IncomingMessage message);

    /// <summary>
    /// The delivery failed: the message is settled as <c>modified</c> with delivery-failed, so the broker makes it available
    /// again and counts the attempt (a plain <c>released</c> is not counted, and the delivery count would never grow).
    /// </summary>
    void Release(IncomingMessage message);

    /// <summary>The message can never be delivered: the broker dead-letters or drops it.</summary>
    void Reject(IncomingMessage message);
}
