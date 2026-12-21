using System.Reflection;

namespace TabTabGo.WebStream.Notification.Tests;

public class SmokeTests
{
    [Fact]
    public void Package_Assembly_Loads()
    {
        var assembly = Assembly.Load("TabTabGo.WebStream.Notification");

        Assert.Equal("TabTabGo.WebStream.Notification", assembly.GetName().Name);
    }
}
