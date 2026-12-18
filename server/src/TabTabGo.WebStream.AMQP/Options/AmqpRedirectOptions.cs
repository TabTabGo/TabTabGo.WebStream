namespace TabTabGo.WebStream.AMQP;

/// <summary>
/// Settings of the AMQP 1.0 redirect, bound from <c>WebStream:Amqp</c> and then from code (code wins). The password and the
/// shared secret come from configuration backed by a secret store (<c>WebStream__Amqp__Password</c>,
/// <c>WebStream__Amqp__SharedSecret</c>), never from code or a committed file.
/// </summary>
public class AmqpRedirectOptions
{
    /// <summary>The configuration section, under <c>WebStream</c>, the options are bound from.</summary>
    public const string SectionName = "Amqp";

    /// <summary>The broker host name; required.</summary>
    public string Host { get; set; } = string.Empty;

    /// <summary>The broker port; 5671 for AMQPS, 5672 for plain AMQP unless set.</summary>
    public int Port { get; set; } = 5671;

    /// <summary>Uses TLS (<c>amqps</c>). On by default; it may be turned off only in the Development environment.</summary>
    public bool UseTls { get; set; } = true;

    /// <summary>The user name for SASL PLAIN; may be empty for a broker that allows anonymous access.</summary>
    public string UserName { get; set; } = string.Empty;

    /// <summary>The password. Secret: bind it from a secret store, never set it in code or a file in the repository.</summary>
    public string Password { get; set; } = string.Empty;

    /// <summary>The AMQP virtual host (the <c>hostname</c> of the open frame), when the broker uses one.</summary>
    public string VirtualHost { get; set; } = string.Empty;

    /// <summary>
    /// The address every instance publishes to (for example a fan-out exchange <c>/exchanges/webstream.redirect</c> or a
    /// service bus topic). Required. The broker topology is the host's.
    /// </summary>
    public string PublishAddress { get; set; } = string.Empty;

    /// <summary>
    /// The address this instance consumes: its own queue or subscription, bound to <see cref="PublishAddress"/>. The text
    /// <c>{InstanceId}</c> is replaced by <see cref="InstanceId"/>. Required when <see cref="Consume"/> is set.
    /// </summary>
    public string ConsumeAddress { get; set; } = string.Empty;

    /// <summary>
    /// Identifies this instance. Messages this instance published are accepted without delivery when they come back. Unique
    /// per running instance; when empty, a name made of the machine name and a random suffix is used.
    /// </summary>
    public string InstanceId { get; set; } = string.Empty;

    /// <summary>Consumes the redirected pushes of the other instances. A host that only publishes sets it to <c>false</c>.</summary>
    public bool Consume { get; set; } = true;

    /// <summary>
    /// How often a message is delivered before it is rejected (dead-lettered when the broker is set up for it). Failed
    /// deliveries are released and retried until this many attempts were made.
    /// </summary>
    public int MaxDeliveryAttempts { get; set; } = 5;

    /// <summary>How many messages the broker may have in flight to this instance at once.</summary>
    public int PrefetchCount { get; set; } = 20;

    /// <summary>The longest wait between two reconnect attempts; the wait grows from 1 second.</summary>
    public TimeSpan ReconnectMaxDelay { get; set; } = TimeSpan.FromSeconds(30);

    /// <summary>How long a publish may take before it fails.</summary>
    public TimeSpan SendTimeout { get; set; } = TimeSpan.FromSeconds(10);

    /// <summary>
    /// The shared secret: every published message is signed with HMAC-SHA256 (the signature covers the send time) and the
    /// consumer rejects unsigned, wrongly signed, v1 and stale (older than 5 minutes) messages. Required outside the
    /// Development environment; the host fails at start without it. Secret: bind it from a secret store.
    /// </summary>
    public string? SharedSecret { get; set; }

    /// <summary>The settings without the password and the shared secret.</summary>
    public override string ToString() =>
        $"Amqp {{ Host = {Host}, Port = {Port}, UseTls = {UseTls}, UserName = {UserName}, Password = {Redact(Password)}, "
        + $"PublishAddress = {PublishAddress}, ConsumeAddress = {ConsumeAddress}, InstanceId = {InstanceId}, Consume = {Consume}, "
        + $"SharedSecret = {Redact(SharedSecret)} }}";

    private static string Redact(string? secret) => string.IsNullOrEmpty(secret) ? "(not set)" : "***";
}
