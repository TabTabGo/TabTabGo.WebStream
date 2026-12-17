using System.Reflection;

namespace TabTabGo.WebStream.Notification.API.Tests;

public class SmokeTests
{
    [Fact]
    public void Package_Assembly_Loads()
    {
        var assembly = Assembly.Load("TabTabGo.WebStream.Notification.API");

        Assert.Equal("TabTabGo.WebStream.Notification.API", assembly.GetName().Name);
    }
}
