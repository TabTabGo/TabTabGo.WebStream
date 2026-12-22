namespace Microsoft.Extensions.DependencyInjection;

/// <summary>
/// The builder returned by <c>AddNotifications</c>: it is where the store is chosen (for example
/// <c>UseEntityFrameworkCore&lt;TContext&gt;()</c>).
/// </summary>
public interface IWebStreamNotificationsBuilder
{
    /// <summary>The WebStream builder the notifications were added to.</summary>
    IWebStreamBuilder WebStream { get; }

    /// <summary>The service collection the builder registers into.</summary>
    IServiceCollection Services { get; }
}
