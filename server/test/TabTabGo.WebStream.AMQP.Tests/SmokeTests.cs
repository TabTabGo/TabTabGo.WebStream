using System.Reflection;

namespace TabTabGo.WebStream.AMQP.Tests;

public class SmokeTests
{
    [Fact]
    public void Package_Assembly_Loads()
    {
        var assembly = Assembly.Load("TabTabGo.WebStream.AMQP");

        Assert.Equal("TabTabGo.WebStream.AMQP", assembly.GetName().Name);
    }
}
