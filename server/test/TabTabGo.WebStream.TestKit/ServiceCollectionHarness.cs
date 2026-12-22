using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace TabTabGo.WebStream.TestKit;

/// <summary>
/// Builds a service provider the way a production host would validate it: scopes and the whole graph are checked at build time.
/// </summary>
public static class ServiceCollectionHarness
{
    /// <summary>An <see cref="IConfiguration"/> with no values.</summary>
    public static IConfiguration EmptyConfiguration() => new ConfigurationBuilder().Build();

    /// <summary>
    /// Builds a provider with <c>ValidateScopes</c> and <c>ValidateOnBuild</c>. An empty configuration is registered when the
    /// caller did not register one.
    /// </summary>
    /// <param name="services">The registrations to build.</param>
    public static ServiceProvider Build(IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        if (!services.Any(d => d.ServiceType == typeof(IConfiguration)))
        {
            services.AddSingleton(EmptyConfiguration());
        }

        return services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });
    }
}
