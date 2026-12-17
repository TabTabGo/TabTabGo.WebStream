using System.Reflection;
using Microsoft.Extensions.DependencyInjection;
using TabTabGo.WebStream.Model;
using TabTabGo.WebStream.Notification.Services;

namespace TabTabGo.WebStream.Notification.API.Tests;

public class SmokeTests
{
    [Fact]
    public void Package_Assembly_Loads()
    {
        var assembly = Assembly.Load("TabTabGo.WebStream.Notification.API");

        Assert.Equal("TabTabGo.WebStream.Notification.API", assembly.GetName().Name);
    }

    [Theory]
    [InlineData("TabTabGo.WebStream")]
    [InlineData("TabTabGo.WebStream.MessageStorage")]
    [InlineData("TabTabGo.WebStream.MessageStorage.EFCore")]
    [InlineData("TabTabGo.WebStream.Notification")]
    [InlineData("TabTabGo.WebStream.Notification.EFCore")]
    [InlineData("TabTabGo.WebStream.Notification.API")]
    [InlineData("TabTabGo.WebStream.AMQP")]
    public void Packages_DoNotReferenceSignalR(string package)
    {
        var references = Assembly.Load(package).GetReferencedAssemblies().Select(a => a.Name ?? string.Empty).ToList();

        Assert.DoesNotContain(references, name =>
            name == "TabTabGo.WebStream.SignalR" || name.StartsWith("Microsoft.AspNetCore.SignalR", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Host_WithoutSignalR_StartsAndDelivers()
    {
        await using var host = await ApiHost.StartAsync();
        await using var scope = host.Services.CreateAsyncScope();

        await scope.ServiceProvider.GetRequiredService<ISendNotification>()
            .SendNotification(UserIdData.From(ApiHost.Alice, ApiHost.Tenant1), new { Text = "hi" });

        Assert.Equal(["push:PushToUserAsync:SendNotification"], scope.ServiceProvider.GetRequiredService<Delivery>().Calls);
        Assert.Single(host.Rows());
    }
}
