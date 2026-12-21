using System.Reflection;

namespace TabTabGo.WebStream.MessageStorage.Tests;

public class SmokeTests
{
    [Fact]
    public void Package_Assembly_Loads()
    {
        var assembly = Assembly.Load("TabTabGo.WebStream.MessageStorage");

        Assert.Equal("TabTabGo.WebStream.MessageStorage", assembly.GetName().Name);
    }
}
