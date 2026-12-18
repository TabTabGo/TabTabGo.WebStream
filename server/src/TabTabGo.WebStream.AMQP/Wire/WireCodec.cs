using System.Text.Json;
using System.Text.Json.Serialization;
using TabTabGo.WebStream.Model;

namespace TabTabGo.WebStream.AMQP.Wire;

/// <summary>One decoded redirected push.</summary>
/// <param name="Origin">The instance that published it, or <c>null</c> for a v1 message.</param>
/// <param name="ConnectionIds">The target connection ids, when the push named connections.</param>
/// <param name="Users">The target users, when the push named users.</param>
/// <param name="Message">The message, with its original id; its data is a <see cref="JsonElement"/>.</param>
/// <param name="SentAt">When the origin published it (UTC), or <c>null</c> for a v1 message.</param>
internal sealed record DecodedPush(string? Origin, IReadOnlyList<string>? ConnectionIds, IReadOnlyList<UserIdData>? Users, WebStreamMessage Message,
    DateTimeOffset? SentAt = null);

/// <summary>
/// The wire contract. v2 is System.Text.Json: <c>{ "v": 2, origin, sentAt?, connectionIds?, users?, message: { id, eventName, data } }</c>,
/// with <c>data</c> serialised verbatim so the client receives the original payload shape. The v1 shape written by 0.1.x
/// (Newtonsoft, PascalCase, no version) is still read.
/// </summary>
internal static class WireCodec
{
    private const int Version = 2;

    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    public static byte[] Encode(string origin, IReadOnlyList<string>? connectionIds, IReadOnlyList<UserIdData>? users, WebStreamMessage message,
        DateTimeOffset? sentAt = null)
    {
        var envelope = new WireEnvelope
        {
            V = Version,
            Origin = origin,
            SentAt = sentAt,
            ConnectionIds = connectionIds?.ToList(),
            Users = users?.Select(u => new WireUser { UserId = u.UserId, TenantId = u.TenantId }).ToList(),
            Message = new WireBody
            {
                Id = message.Id,
                EventName = message.EventName,
                // the payload keeps its own property names: only the envelope is camel-cased
                Data = message.Data is null ? null : JsonSerializer.SerializeToElement(message.Data, JsonSerializerOptions.Default),
            },
        };
        return JsonSerializer.SerializeToUtf8Bytes(envelope, Options);
    }

    /// <exception cref="FormatException">The body is not a redirected push.</exception>
    public static DecodedPush Decode(ReadOnlySpan<byte> body)
    {
        try
        {
            using var document = JsonDocument.Parse(body.ToArray());
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                throw new FormatException("The body is not a JSON object.");
            }

            if (root.TryGetProperty("v", out var version))
            {
                if (version.ValueKind != JsonValueKind.Number || version.GetInt32() != Version)
                {
                    throw new FormatException("Unsupported wire version.");
                }

                var envelope = root.Deserialize<WireEnvelope>(Options) ?? throw new FormatException("Empty envelope.");
                return Build(envelope.Origin, envelope.SentAt, envelope.ConnectionIds, envelope.Users, envelope.Message);
            }

            if (root.EnumerateObject().Any(p => string.Equals(p.Name, "WebStreamMessage", StringComparison.OrdinalIgnoreCase)))
            {
                var legacy = root.Deserialize<LegacyEnvelope>(Options) ?? throw new FormatException("Empty envelope.");
                return Build(null, null, legacy.ConnectionsId, legacy.UserIdData, legacy.WebStreamMessage);
            }

            throw new FormatException("The body is neither a v2 nor a v1 redirected push.");
        }
        catch (Exception exception) when (exception is JsonException or InvalidOperationException or FormatException)
        {
            throw exception as FormatException ?? new FormatException("The body is not a redirected push.", exception);
        }
    }

    private static DecodedPush Build(string? origin, DateTimeOffset? sentAt, List<string>? connectionIds, List<WireUser>? users, WireBody? message)
    {
        // a null entry is a malformed body: it must be a FormatException, never a NullReferenceException further on
        if (connectionIds is not null && connectionIds.Any(id => id is null))
        {
            throw new FormatException("A connection id is null.");
        }

        if (users is not null && users.Any(user => user is null))
        {
            throw new FormatException("A user is null.");
        }

        if (message is null || string.IsNullOrEmpty(message.EventName))
        {
            throw new FormatException("The message has no event name.");
        }

        var hasConnections = connectionIds is { Count: > 0 };
        var hasUsers = users is { Count: > 0 };
        if (!hasConnections && !hasUsers)
        {
            throw new FormatException("The push names neither connections nor users.");
        }

        // a missing id (v1 written by an old publisher) becomes a new one in the constructor
        var webStreamMessage = new WebStreamMessage(message.Id, message.EventName, message.Data is { ValueKind: not JsonValueKind.Null } data ? data : null);
        return new DecodedPush(
            origin,
            hasConnections ? connectionIds : null,
            hasUsers ? users!.Select(u => UserIdData.From(u.UserId ?? string.Empty, u.TenantId)).ToList() : null,
            webStreamMessage,
            sentAt);
    }

    private sealed class WireEnvelope
    {
        public int V { get; set; }

        public string? Origin { get; set; }

        public DateTimeOffset? SentAt { get; set; }

        public List<string>? ConnectionIds { get; set; }

        public List<WireUser>? Users { get; set; }

        public WireBody? Message { get; set; }
    }

    private sealed class LegacyEnvelope
    {
        public List<string>? ConnectionsId { get; set; }

        public List<WireUser>? UserIdData { get; set; }

        public WireBody? WebStreamMessage { get; set; }
    }

    private sealed class WireUser
    {
        public string? UserId { get; set; }

        public string? TenantId { get; set; }
    }

    private sealed class WireBody
    {
        public Guid Id { get; set; }

        public string? EventName { get; set; }

        public JsonElement? Data { get; set; }
    }
}
