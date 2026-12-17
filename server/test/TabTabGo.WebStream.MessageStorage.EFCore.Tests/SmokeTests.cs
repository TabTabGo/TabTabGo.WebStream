using System.Reflection;

namespace TabTabGo.WebStream.MessageStorage.EFCore.Tests;

public class SmokeTests
{
    [Fact]
    public void Package_Assembly_Loads()
    {
        var assembly = Assembly.Load("TabTabGo.WebStream.MessageStorage.EFCore");

        Assert.Equal("TabTabGo.WebStream.MessageStorage.EFCore", assembly.GetName().Name);
    }
}
