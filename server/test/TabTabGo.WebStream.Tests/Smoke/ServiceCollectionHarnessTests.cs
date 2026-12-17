using Microsoft.Extensions.DependencyInjection;
using TabTabGo.WebStream.TestKit;

namespace TabTabGo.WebStream.Tests.Smoke;

public class ServiceCollectionHarnessTests
{
    [Fact]
    public void Build_ScopedServiceResolvedFromRoot_Throws()
    {
        var services = new ServiceCollection();
        services.AddScoped<Marker>();
        services.AddSingleton<Holder>();

        Assert.Throws<AggregateException>(() => ServiceCollectionHarness.Build(services));
    }

    [Fact]
    public void Build_ValidGraph_RegistersEmptyConfiguration()
    {
        using var provider = ServiceCollectionHarness.Build(new ServiceCollection());

        Assert.NotNull(provider.GetService<Microsoft.Extensions.Configuration.IConfiguration>());
    }

    private sealed class Marker;

    private sealed class Holder(Marker marker)
    {
        public Marker Marker { get; } = marker;
    }
}
