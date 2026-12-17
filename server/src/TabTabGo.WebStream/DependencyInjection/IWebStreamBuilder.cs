using Microsoft.Extensions.Configuration;

namespace Microsoft.Extensions.DependencyInjection;

/// <summary>
/// The builder returned by <c>AddWebStream</c>. Packages add their setup as extension methods on it, in the same way
/// <c>AddSignalR</c> extends <c>ISignalRServerBuilder</c>.
/// </summary>
public interface IWebStreamBuilder
{
    /// <summary>The service collection the builder registers into.</summary>
    IServiceCollection Services { get; }

    /// <summary>
    /// The <c>WebStream</c> configuration section given to <c>AddWebStream</c>, or <c>null</c> when only code settings apply.
    /// Packages bind their own sub-section from it.
    /// </summary>
    IConfiguration? Configuration { get; }
}
