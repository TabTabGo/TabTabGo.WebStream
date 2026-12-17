using TabTabGo.WebStream.Model;

namespace TabTabGo.WebStream.AMQP.Wire;

/// <summary>One decoded redirected push.</summary>
/// <param name="Origin">The instance that published it, or <c>null</c> for a v1 message.</param>
/// <param name="ConnectionIds">The target connection ids, when the push named connections.</param>
/// <param name="Users">The target users, when the push named users.</param>
/// <param name="Message">The message, with its original id.</param>
internal sealed record DecodedPush(string? Origin, IReadOnlyList<string>? ConnectionIds, IReadOnlyList<UserIdData>? Users, WebStreamMessage Message);

/// <summary>The wire contract: v2 is System.Text.Json; the v1 shape written by 0.1.x (Newtonsoft) is still read.</summary>
internal static class WireCodec
{
    public static byte[] Encode(string origin, IReadOnlyList<string>? connectionIds, IReadOnlyList<UserIdData>? users, WebStreamMessage message)
    {
        // TODO: red stub, implemented in the fix commit
        _ = (origin, connectionIds, users, message);
        throw new NotImplementedException();
    }

    /// <exception cref="FormatException">The body is not a redirected push.</exception>
    public static DecodedPush Decode(ReadOnlySpan<byte> body)
    {
        _ = body.Length;
        throw new NotImplementedException();
    }
}
