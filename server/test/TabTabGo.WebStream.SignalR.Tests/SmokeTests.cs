using System.Reflection;

namespace TabTabGo.WebStream.SignalR.Tests;

public class SmokeTests
{
    [Fact]
    public void Package_Assembly_Loads()
    {
        var assembly = Assembly.Load("TabTabGo.WebStream.SignalR");

        Assert.Equal("TabTabGo.WebStream.SignalR", assembly.GetName().Name);
    }
}
