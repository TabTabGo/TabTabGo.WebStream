using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Moq;
using TabTabGo.WebStream.AMQP.Options;
using TabTabGo.WebStream.AMQP.Services;
using TabTabGo.WebStream.AMQP.Transport;
using TabTabGo.WebStream.TestKit;

namespace TabTabGo.WebStream.AMQP.Tests;

public class SetupAndOptionsTests
{
    private sealed class Target : RecordingPushEvent;

    private static AmqpRedirectOptions Valid() => new()
    {
        Host = "broker.test",
        PublishAddress = "/exchanges/webstream",
        ConsumeAddress = "/queues/webstream.{InstanceId}",
        SharedSecret = "test-secret",
    };

    private static ValidateOptionsResult Validate(AmqpRedirectOptions options, string? environment = "Production")
    {
        var host = new Mock<IHostEnvironment>();
        host.SetupGet(h => h.EnvironmentName).Returns(environment ?? "Production");
        return new AmqpRedirectOptionsValidator(host.Object).Validate(null, options);
    }

    private static ServiceProvider Provider(Action<AmqpRedirectOptions>? configure = null, IConfiguration? section = null, string environment = "Production")
    {
        var services = new ServiceCollection();
        services.AddSingleton<IAmqpTransport>(new FakeTransport(new FakeBroker()));
        var host = new Mock<IHostEnvironment>();
        host.SetupGet(h => h.EnvironmentName).Returns(environment);
        services.AddSingleton(host.Object);
        var web = section is null ? services.AddWebStream() : services.AddWebStream(section);
        web.AddPushEvent<Target>().AddAmqpRedirect(o =>
        {
            configure?.Invoke(o);
            o.SharedSecret ??= "test-secret";
        });
        return services.BuildServiceProvider();
    }

    [Fact]
    public void Options_Defaults()
    {
        var options = new AmqpRedirectOptions();

        Assert.Equal("Amqp", AmqpRedirectOptions.SectionName);
        Assert.True(options.UseTls);
        Assert.True(options.Consume);
        Assert.Equal(5, options.MaxDeliveryAttempts);
        Assert.Equal(20, options.PrefetchCount);
        Assert.Equal(TimeSpan.FromSeconds(30), options.ReconnectMaxDelay);
        Assert.Equal(TimeSpan.FromSeconds(10), options.SendTimeout);
        Assert.Null(options.SharedSecret);
    }

    [Fact]
    public void Options_ToString_Redacted()
    {
        var options = Valid();
        options.UserName = "webstream";
        options.Password = "p@ss:w/ord%";
        options.SharedSecret = "signing-key";

        var text = options.ToString();

        Assert.DoesNotContain("p@ss", text);
        Assert.DoesNotContain("signing-key", text);
        Assert.Contains("webstream", text);
        Assert.Contains("broker.test", text);
        Assert.Contains("***", text);
        Assert.Contains("(not set)", new AmqpRedirectOptions().ToString());
    }

    [Fact]
    public void Options_Validation_RequiresHostAndAddresses()
    {
        var failures = Validate(new AmqpRedirectOptions()).Failures!.ToList();

        Assert.Contains(failures, f => f.Contains("WebStream:Amqp:Host"));
        Assert.Contains(failures, f => f.Contains("WebStream:Amqp:PublishAddress"));
        Assert.Contains(failures, f => f.Contains("WebStream:Amqp:ConsumeAddress"));
    }

    [Fact]
    public void Options_Validation_PublishOnlyHost_NeedsNoConsumeAddress()
    {
        var options = Valid();
        options.Consume = false;
        options.ConsumeAddress = string.Empty;

        Assert.True(Validate(options).Succeeded);
    }

    [Fact]
    public void Options_Validation_TlsMayBeOffOnlyInDevelopment()
    {
        var options = Valid();
        options.UseTls = false;

        var production = Validate(options);
        var development = Validate(options, "Development");
        var noEnvironment = new AmqpRedirectOptionsValidator().Validate(null, options);

        Assert.Contains("UseTls", string.Join(' ', production.Failures!));
        Assert.True(development.Succeeded);
        Assert.False(noEnvironment.Succeeded);
    }

    [Fact]
    public void Options_Validation_SharedSecretRequiredOutsideDevelopment()
    {
        var options = Valid();
        options.SharedSecret = null;

        var production = Validate(options);
        var noEnvironment = new AmqpRedirectOptionsValidator().Validate(null, options);
        options.SharedSecret = "  ";
        var blank = Validate(options);

        Assert.Contains("WebStream:Amqp:SharedSecret", string.Join(' ', production.Failures!));
        Assert.False(noEnvironment.Succeeded);
        Assert.False(blank.Succeeded);
    }

    [Fact]
    public void Options_Validation_SharedSecretNotRequiredInDevelopment()
    {
        var options = Valid();
        options.SharedSecret = null;

        Assert.True(Validate(options, "Development").Succeeded);
    }

    [Theory]
    [InlineData(nameof(AmqpRedirectOptions.Port), 0)]
    [InlineData(nameof(AmqpRedirectOptions.Port), 70000)]
    [InlineData(nameof(AmqpRedirectOptions.MaxDeliveryAttempts), 0)]
    [InlineData(nameof(AmqpRedirectOptions.PrefetchCount), 0)]
    public void Options_Validation_RangeChecks(string property, int value)
    {
        var options = Valid();
        typeof(AmqpRedirectOptions).GetProperty(property)!.SetValue(options, value);

        var failure = Validate(options);

        Assert.False(failure.Succeeded);
        Assert.Contains(property, string.Join(' ', failure.Failures!));
    }

    [Fact]
    public void Options_Validation_TimingChecks()
    {
        var options = Valid();
        options.ReconnectMaxDelay = TimeSpan.FromMilliseconds(10);
        options.SendTimeout = TimeSpan.Zero;

        Assert.False(Validate(options).Succeeded);
        Assert.True(Validate(Valid()).Succeeded);
    }

    [Fact]
    public void AddAmqpRedirect_BindsFromWebStreamAmqp_CodeWins_AndGeneratesAnInstanceId()
    {
        var section = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Amqp:Host"] = "from-config",
                ["Amqp:PublishAddress"] = "/exchanges/x",
                ["Amqp:ConsumeAddress"] = "/queues/{InstanceId}",
                ["Amqp:Password"] = "from-secret-store",
                ["Amqp:Consume"] = "false",
            })
            .Build();
        using var provider = Provider(o => o.Host = "from-code", section);

        var options = provider.GetRequiredService<IOptions<AmqpRedirectOptions>>().Value;

        Assert.Equal("from-code", options.Host);
        Assert.Equal("from-secret-store", options.Password);
        Assert.False(options.Consume);
        Assert.False(string.IsNullOrWhiteSpace(options.InstanceId));
        Assert.StartsWith(Environment.MachineName, options.InstanceId);
    }

    [Fact]
    public void AddAmqpRedirect_ExplicitInstanceId_IsKept()
    {
        using var provider = Provider(o =>
        {
            o.Host = "h";
            o.PublishAddress = "/p";
            o.ConsumeAddress = "/c";
            o.InstanceId = "api-01";
        });

        Assert.Equal("api-01", provider.GetRequiredService<IOptions<AmqpRedirectOptions>>().Value.InstanceId);
    }

    [Fact]
    public void AddAmqpRedirect_InvalidOptions_FailAtStart()
    {
        using var provider = Provider();

        var failure = Assert.Throws<OptionsValidationException>(() => provider.GetRequiredService<IStartupValidator>().Validate());

        Assert.Contains("WebStream:Amqp:Host", string.Join(' ', failure.Failures));
    }

    [Fact]
    public void AddAmqpRedirect_ValidOptions_PassAtStart()
    {
        using var provider = Provider(o =>
        {
            o.Host = "h";
            o.PublishAddress = "/p";
            o.ConsumeAddress = "/c";
        });

        provider.GetRequiredService<IStartupValidator>().Validate();
    }

    [Fact]
    public void AddAmqpRedirect_RegistersTheOriginStepAndTheConsumerOnce()
    {
        var services = new ServiceCollection();
        var web = services.AddWebStream().AddPushEvent<Target>();

        web.AddAmqpRedirect();
        web.AddAmqpRedirect();

        Assert.Single(services, d => d.ServiceType == typeof(AmqpPushRedirect));
        Assert.Single(services, d => d.ServiceType == typeof(IHostedService) && d.ImplementationType == typeof(AmqpRedirectConsumer));
        Assert.Single(services, d => d.ServiceType == typeof(IAmqpTransport));
        Assert.Single(services, d => d.ServiceType == typeof(IValidateOptions<AmqpRedirectOptions>));
    }

    [Fact]
    public void AddAmqpRedirect_NullBuilder_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => ((IWebStreamBuilder)null!).AddAmqpRedirect());
    }

    [Fact]
    public void Options_PasswordWithReservedChars_BuildsTheAddressFromItsParts()
    {
        var options = Valid();
        options.UserName = "web stream@corp";
        options.Password = "p@ss:w/ord%20?#";
        options.Port = 5671;

        var address = AmqpNetLiteTransport.CreateAddress(options);

        Assert.Equal("broker.test", address.Host);
        Assert.Equal(5671, address.Port);
        Assert.Equal("web stream@corp", address.User);
        Assert.Equal("p@ss:w/ord%20?#", address.Password);
        Assert.Equal("AMQPS", address.Scheme);
        Assert.Equal("/", address.Path);
    }

    [Fact]
    public void CreateAddress_WithoutTls_UsesPlainAmqp_AndNoCredentialsWhenNoneAreSet()
    {
        var options = Valid();
        options.UseTls = false;
        options.Port = 5672;

        var address = AmqpNetLiteTransport.CreateAddress(options);

        Assert.Equal("AMQP", address.Scheme);
        Assert.Null(address.User);
    }

    [Fact]
    public void Backoff_DoublesFromOneSecondUpToTheCeiling_AndResets()
    {
        var backoff = new ReconnectBackoff(TimeSpan.FromSeconds(30));

        var delays = Enumerable.Range(0, 8).Select(_ => backoff.NextDelay().TotalSeconds).ToList();
        backoff.Reset();

        Assert.Equal([1d, 2, 4, 8, 16, 30, 30, 30], delays);
        Assert.Equal(1, backoff.NextDelay().TotalSeconds);
    }
}
