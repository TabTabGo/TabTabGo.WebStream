namespace Microsoft.Extensions.DependencyInjection;

/// <summary>
/// The builder returned by <c>AddMessageStorage</c>: it is where the store is chosen (for example
/// <c>UseEntityFrameworkCore&lt;TContext&gt;()</c>).
/// </summary>
public interface IWebStreamMessageStorageBuilder
{
    /// <summary>The WebStream builder the storage was added to.</summary>
    IWebStreamBuilder WebStream { get; }

    /// <summary>The service collection the builder registers into.</summary>
    IServiceCollection Services { get; }
}
