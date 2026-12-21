namespace TabTabGo.WebStream.Services.Contract;

/// <summary>
/// A push that only reaches the delivery targets of this instance: no origin step (message persistence, forwarding to
/// other instances) runs. Transports that receive a push forwarded from another instance deliver through this port, so a
/// forwarded message is never stored or forwarded again.
/// </summary>
public interface ILocalPushEvent : IPushEvent
{
}
