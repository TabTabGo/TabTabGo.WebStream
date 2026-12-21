using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace TabTabGo.WebStream.DependencyInjection;

/// <summary>The builder <c>AddWebStream</c> returns: it only carries the collection and the configuration section.</summary>
internal sealed class WebStreamBuilder(IServiceCollection services, IConfiguration? configuration) : IWebStreamBuilder
{
    public IServiceCollection Services { get; } = services;

    public IConfiguration? Configuration { get; } = configuration;
}
