using System.Reflection;

namespace TabTabGo.WebStream.Notification.EFCore.Tests;

public class SmokeTests
{
    [Fact]
    public void Package_Assembly_Loads()
    {
        var assembly = Assembly.Load("TabTabGo.WebStream.Notification.EFCore");

        Assert.Equal("TabTabGo.WebStream.Notification.EFCore", assembly.GetName().Name);
    }
}
