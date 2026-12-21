using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Testing;
using TabTabGo.WebStream.DependencyInjection;
using TabTabGo.WebStream.Model;
using TabTabGo.WebStream.Pipeline;
using TabTabGo.WebStream.Services.Contract;
using TabTabGo.WebStream.TestKit;

namespace TabTabGo.WebStream.Tests.Pipeline;

[Collection(TelemetryCollection.Name)]
public class PushPipelineTests
{
    private static readonly UserIdData User = UserIdData.From("u1", "t1");

    private static ServiceProvider Provider(Journal journal, Action<IWebStreamBuilder> setup, Action<IServiceCollection>? more = null)
    {
        var services = new ServiceCollection();
        services.AddSingleton(journal);
        more?.Invoke(services);
        setup(services.AddWebStream());
        return ServiceCollectionHarness.Build(services);
    }

    [Fact]
    public async Task PushPipeline_OriginStepsRunBeforeDelivery()
    {
        var journal = new Journal();
        using var provider = Provider(
            journal,
            b => b.AddPushEvent<DeliveryA>().AddOriginPushEvent<OriginA>().AddPushEvent<DeliveryB>().AddOriginPushEvent<OriginB>());
        using var scope = provider.CreateScope();
        var push = scope.ServiceProvider.GetRequiredService<IPushEvent>();
        var message = new WebStreamMessage("e", null);

        await push.PushAsync("c1", message);
        await push.PushAsync(["c1", "c2"], message);
        await push.PushToUserAsync(User, message);
        await push.PushToUserAsync([User], message);

        var perPush = new[] { "originA", "originB", "deliveryA", "deliveryB" };
        var expected = new[] { "PushAsync", "PushAsync", "PushToUserAsync", "PushToUserAsync" }
            .SelectMany(method => perPush.Select(name => $"{name}:{method}:e"));
        Assert.Equal(expected, journal);
    }

    [Fact]
    public async Task PushPipeline_OriginStepFails_NoDelivery()
    {
        var journal = new Journal();
        var failing = new RecordingPushEvent("failing", journal) { Failure = new InvalidOperationException("origin failed") };
        var later = new RecordingPushEvent("later", journal);
        var pipeline = new PushPipeline([failing], [later]);

        var failure = await Assert.ThrowsAsync<InvalidOperationException>(
            () => pipeline.PushToUserAsync(User, new WebStreamMessage("e", null)));

        Assert.Equal("origin failed", failure.Message);
        Assert.Equal(["failing:PushToUserAsync:e"], journal);
        Assert.Empty(later.Calls);
    }

    [Fact]
    public async Task PushPipeline_PassesTheTokenToEveryStep()
    {
        var first = new RecordingPushEvent("first");
        var second = new RecordingPushEvent("second");
        var pipeline = new PushPipeline([], [first, second]);
        using var source = new CancellationTokenSource();

        await pipeline.PushAsync("c1", new WebStreamMessage("e", null), source.Token);

        Assert.Equal(source.Token, first.LastToken);
        Assert.Equal(source.Token, second.LastToken);
    }

    [Fact]
    public async Task LocalPushEvent_ExcludesOriginSteps()
    {
        var journal = new Journal();
        using var provider = Provider(journal, b => b.AddOriginPushEvent<OriginA>().AddPushEvent<DeliveryA>().AddPushEvent<DeliveryB>());
        using var scope = provider.CreateScope();
        var local = scope.ServiceProvider.GetRequiredService<ILocalPushEvent>();
        var message = new WebStreamMessage("e", null);

        await local.PushAsync("c1", message);
        await local.PushAsync(["c1"], message);
        await local.PushToUserAsync(User, message);
        await local.PushToUserAsync([User], message);

        Assert.DoesNotContain(journal, entry => entry.StartsWith("originA", StringComparison.Ordinal));
        Assert.Equal(8, journal.Count);
        Assert.Equal("deliveryA:PushAsync:e", journal[0]);
        Assert.Equal("deliveryB:PushAsync:e", journal[1]);
    }

    [Fact]
    public async Task LocalPushPipeline_TargetFails_OtherTargetsStillRun()
    {
        var failing = new RecordingPushEvent("failing") { Failure = new InvalidOperationException("target failed") };
        var later = new RecordingPushEvent("later");
        var local = new LocalPushPipeline([failing, later]);

        await Assert.ThrowsAsync<InvalidOperationException>(() => local.PushAsync("c1", new WebStreamMessage("e", null)));

        Assert.Single(later.Calls);
    }

    [Fact]
    public async Task IPushEvent_And_ILocalPushEvent_AreDifferentPipelines()
    {
        var journal = new Journal();
        using var provider = Provider(journal, b => b.AddOriginPushEvent<OriginA>().AddPushEvent<DeliveryA>());
        using var scope = provider.CreateScope();

        await scope.ServiceProvider.GetRequiredService<IPushEvent>().PushAsync("c1", new WebStreamMessage("e", null));

        Assert.Equal(["originA:PushAsync:e", "deliveryA:PushAsync:e"], journal);
        Assert.NotSame(scope.ServiceProvider.GetRequiredService<IPushEvent>(), scope.ServiceProvider.GetRequiredService<ILocalPushEvent>());
    }

    [Fact]
    public async Task ConnectionManager_ThroughDi_CallsEveryRegisteredManagerWithParametersAndToken()
    {
        var journal = new Journal();
        using var provider = Provider(
            journal,
            b => b.AddPushEvent<DeliveryA>().AddConnectionManager<ManagerA>().AddConnectionManager<ManagerB>());
        using var scope = provider.CreateScope();
        var parameters = new Dictionary<string, object> { ["k"] = "v" };
        using var source = new CancellationTokenSource();

        await scope.ServiceProvider.GetRequiredService<IConnectionManager>()
            .RegisterConnectionAsync("c1", User, parameters, source.Token);

        foreach (var manager in new RecordingConnectionManager[]
                 {
                     scope.ServiceProvider.GetRequiredService<ManagerA>(), scope.ServiceProvider.GetRequiredService<ManagerB>(),
                 })
        {
            var call = Assert.Single(manager.Calls);
            Assert.Same(parameters, call.Parameters);
            Assert.Equal(source.Token, call.Token);
        }
    }

    [Fact]
    public async Task UserConnections_ThroughDi_CombinesTheRegisteredSources()
    {
        var journal = new Journal();
        using var provider = Provider(journal, b => b.AddPushEvent<DeliveryA>().AddUserConnections<SourceA>().AddUserConnections<SourceB>());
        using var scope = provider.CreateScope();
        var connections = scope.ServiceProvider.GetRequiredService<IUserConnections>();

        var alice = await connections.GetUserConnectionIdsAsync(UserIdData.From("alice", "t1"));
        var owner = await connections.GetUserIdByConnectionIdAsync("b1");

        Assert.Equal(["a1", "a2"], alice);
        Assert.Equal(UserIdData.From("bob", "t1"), owner);
    }

    [Fact]
    public void UserConnections_NoSourceRegistered_IsEmpty()
    {
        var journal = new Journal();
        using var provider = Provider(journal, b => b.AddPushEvent<DeliveryA>());
        using var scope = provider.CreateScope();
        var connections = scope.ServiceProvider.GetRequiredService<IUserConnections>();

        Assert.Empty(connections.GetUserConnectionIds(User));
        Assert.Null(connections.GetUserIdByConnectionId("c1"));
    }

    [Fact]
    public async Task LogPushes_DefaultDoesNotLogPayload_ThroughDi()
    {
        var journal = new Journal();
        using var provider = Provider(
            journal,
            b => b.AddPushEvent<DeliveryA>(),
            services => services.AddLogging(logging => logging.SetMinimumLevel(LogLevel.Debug).AddFakeLogging()));
        using var scope = provider.CreateScope();

        await scope.ServiceProvider.GetRequiredService<IPushEvent>().PushAsync("c1", new WebStreamMessage("e", "secret-body"));

        Assert.DoesNotContain(provider.GetFakeLogCollector().GetSnapshot(), r => r.Category!.StartsWith("TabTabGo.WebStream", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task LogPushes_Enabled_LogsAtDebugAndPayloadOnlyWhenAsked(bool logPayloads)
    {
        var journal = new Journal();
        var services = new ServiceCollection();
        services.AddSingleton(journal);
        services.AddLogging(logging => logging.SetMinimumLevel(LogLevel.Debug).AddFakeLogging());
        services.AddWebStream(o =>
        {
            o.LogPushes = true;
            o.LogPayloads = logPayloads;
        }).AddPushEvent<DeliveryA>();
        using var provider = ServiceCollectionHarness.Build(services);
        using var scope = provider.CreateScope();

        await scope.ServiceProvider.GetRequiredService<IPushEvent>().PushAsync("c1", new WebStreamMessage("e", "secret-body"));

        var record = Assert.Single(provider.GetFakeLogCollector().GetSnapshot(), r => r.Category == "TabTabGo.WebStream.Push");
        Assert.Equal(LogLevel.Debug, record.Level);
        Assert.Equal(logPayloads, record.Message.Contains("secret-body", StringComparison.Ordinal));
        Assert.Equal(["deliveryA:PushAsync:e"], journal);
    }

    [Fact]
    public async Task ReceiveLogging_Enabled_LogsAtDebugWithoutPayloadByDefault()
    {
        var journal = new Journal();
        var services = new ServiceCollection();
        services.AddSingleton(journal);
        services.AddLogging(logging => logging.SetMinimumLevel(LogLevel.Debug).AddFakeLogging());
        services.AddWebStream(o => o.LogReceivedEvents = true).AddPushEvent<DeliveryA>().AddEventHandler<HandlerA>();
        using var provider = ServiceCollectionHarness.Build(services);
        using var scope = provider.CreateScope();

        await scope.ServiceProvider.GetRequiredService<IReceiveEvent>()
            .OnEventReceived(User, new WebStreamMessage("chat", "secret-body"), CancellationToken.None);

        var record = Assert.Single(provider.GetFakeLogCollector().GetSnapshot(), r => r.Category == "TabTabGo.WebStream.Receive");
        Assert.Equal(LogLevel.Debug, record.Level);
        Assert.Contains("chat", record.Message);
        Assert.DoesNotContain("secret-body", record.Message);
        Assert.Equal(["A:chat"], journal);
    }

    [Fact]
    public async Task ReceiveLogging_WithLogPayloads_IncludesPayload()
    {
        var logger = new FakeLogger();
        var logging = new TabTabGo.WebStream.Services.EventHandlersServices.LogRecevedEvents(logger, logPayloads: true);

        await logging.OnEventReceived(User, new WebStreamMessage("chat", "secret-body"));

        Assert.Contains("secret-body", Assert.Single(logger.Collector.GetSnapshot()).Message);
    }

    [Fact]
    public async Task PushPipeline_EnumeratesTargetsOnce()
    {
        var first = new RecordingPushEvent("first");
        var second = new RecordingPushEvent("second");
        var pipeline = new PushPipeline([], [first, second]);
        var enumerations = 0;

        IEnumerable<string> Ids()
        {
            enumerations++;
            yield return "c1";
            yield return "c2";
        }

        await pipeline.PushAsync(Ids(), new WebStreamMessage("e", null));

        Assert.Equal(1, enumerations);
    }

    [Fact]
    public async Task PushPipeline_TargetFails_OtherTargetsStillRun()
    {
        var failing = new RecordingPushEvent("failing") { Failure = new InvalidOperationException("target failed") };
        var later = new RecordingPushEvent("later");
        var pipeline = new PushPipeline([], [failing, later]);

        var failure = await Assert.ThrowsAsync<InvalidOperationException>(() => pipeline.PushToUserAsync(User, new WebStreamMessage("e", null)));

        Assert.Equal("target failed", failure.Message);
        Assert.Single(later.Calls);
    }

    [Fact]
    public async Task PushPipeline_TwoTargetsFail_AggregateException()
    {
        var first = new RecordingPushEvent("first") { Failure = new InvalidOperationException("one") };
        var second = new RecordingPushEvent("second") { Failure = new ArgumentException("two") };
        var pipeline = new PushPipeline([], [first, second]);

        var failure = await Assert.ThrowsAsync<AggregateException>(() => pipeline.PushAsync("c1", new WebStreamMessage("e", null)));

        Assert.Equal(2, failure.InnerExceptions.Count);
        Assert.IsType<InvalidOperationException>(failure.InnerExceptions[0]);
        Assert.IsType<ArgumentException>(failure.InnerExceptions[1]);
    }

    [Fact]
    public async Task LocalPushPipeline_TwoTargetsFail_AggregateException()
    {
        var first = new RecordingPushEvent("first") { Failure = new InvalidOperationException("one") };
        var second = new RecordingPushEvent("second") { Failure = new ArgumentException("two") };
        var local = new LocalPushPipeline([first, second]);

        var failure = await Assert.ThrowsAsync<AggregateException>(() => local.PushToUserAsync(User, new WebStreamMessage("e", null)));

        Assert.Equal(["one", "two"], failure.InnerExceptions.Select(e => e.Message.Split(' ')[0]));
    }

    [Fact]
    public async Task PushPipeline_TargetCancelled_RethrowsWithoutRunningRest()
    {
        using var source = new CancellationTokenSource();
        source.Cancel();
        var cancelled = new RecordingPushEvent("cancelled") { Failure = new OperationCanceledException(source.Token) };
        var later = new RecordingPushEvent("later");
        var pipeline = new PushPipeline([], [cancelled, later]);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => pipeline.PushAsync("c1", new WebStreamMessage("e", null), source.Token));

        Assert.Empty(later.Calls);
    }

    [Fact]
    public async Task PushPipeline_OriginFailureAndTargetFailure_CountFailureOncePerPush()
    {
        var failing = new RecordingPushEvent { Failure = new InvalidOperationException("x") };
        var other = new RecordingPushEvent { Failure = new InvalidOperationException("y") };
        var pipeline = new PushPipeline([], [failing, other]);
        var counted = new List<string>();
        using var listener = new System.Diagnostics.Metrics.MeterListener();
        listener.InstrumentPublished = (instrument, l) =>
        {
            if (instrument.Name == "webstream.push.count")
            {
                l.EnableMeasurementEvents(instrument);
            }
        };
        listener.SetMeasurementEventCallback<long>((_, value, tags, _) => counted.Add($"{tags.ToArray().Single().Value}:{value}"));
        listener.Start();

        await Assert.ThrowsAsync<AggregateException>(() => pipeline.PushAsync("c1", new WebStreamMessage("e", null)));

        Assert.Equal(["failure:1"], counted);
    }
}
