using Microsoft.Extensions.DependencyInjection;
using TabTabGo.WebStream.DependencyInjection;
using TabTabGo.WebStream.Model;
using TabTabGo.WebStream.Pipeline;
using TabTabGo.WebStream.Services.Contract;

namespace TabTabGo.WebStream.Tests.Pipeline;

public class EventDispatcherTests
{
    private static readonly UserIdData User = UserIdData.From("u1", "t1");

    private static EventDispatcher Dispatcher(IServiceCollection services, params HandlerRegistration[] registrations)
    {
        var provider = services.BuildServiceProvider();
        return new EventDispatcher(provider, registrations);
    }

    [Fact]
    public async Task EventDispatcher_AwaitsHandlersInOrder_FirstExceptionPropagates()
    {
        var journal = new List<string>();
        var services = new ServiceCollection()
            .AddSingleton(new SlowHandler(journal, "first"))
            .AddSingleton(new FailingHandler(journal));
        var dispatcher = Dispatcher(
            services,
            new HandlerRegistration(typeof(SlowHandler), null, null),
            new HandlerRegistration(typeof(FailingHandler), null, null));

        var failure = await Assert.ThrowsAsync<InvalidOperationException>(
            () => dispatcher.OnEventReceived(User, new WebStreamMessage("e", null), CancellationToken.None));

        Assert.Equal("boom", failure.Message);
        // the slow handler finished (was awaited) before the failing one ran
        Assert.Equal(["first:done", "failing"], journal);
    }

    [Fact]
    public async Task EventDispatcher_HandlerRunsToCompletionBeforeReturn()
    {
        var journal = new List<string>();
        var services = new ServiceCollection().AddSingleton(new SlowHandler(journal, "only"));
        var dispatcher = Dispatcher(services, new HandlerRegistration(typeof(SlowHandler), null, null));

        await dispatcher.OnEventReceived(User, new WebStreamMessage("e", null), CancellationToken.None);

        Assert.Equal(["only:done"], journal);
    }

    [Fact]
    public async Task EventDispatcher_NoHandler_Ignores()
    {
        var dispatcher = Dispatcher(new ServiceCollection());

        await dispatcher.OnEventReceived(User, new WebStreamMessage("e", null), CancellationToken.None);
        await dispatcher.OnEventReceived(User, new WebStreamMessage("e", null));
    }

    [Fact]
    public async Task EventDispatcher_NullEventName_NoMatch()
    {
        var journal = new List<string>();
        var services = new ServiceCollection().AddSingleton(new SlowHandler(journal, "h"));
        var dispatcher = Dispatcher(
            services,
            new HandlerRegistration(typeof(SlowHandler), "chat", null),
            new HandlerRegistration(typeof(SlowHandler), null, m => m.EventName.StartsWith("c", StringComparison.Ordinal)),
            new HandlerRegistration(typeof(SlowHandler), null, null));
        // justified: a client can send JSON without an event name, which deserialises to null despite the annotation
        var message = new WebStreamMessage(null!, "payload");

        await dispatcher.OnEventReceived(User, message, CancellationToken.None);

        Assert.Empty(journal);
    }

    [Fact]
    public async Task EventDispatcher_MatchesByNameOrdinalExactPredicateAndAll()
    {
        var journal = new List<string>();
        var services = new ServiceCollection()
            .AddSingleton(new SlowHandler(journal, "name"))
            .AddSingleton(new OtherHandler(journal, "predicate"))
            .AddSingleton(new ThirdHandler(journal, "all"));
        var dispatcher = Dispatcher(
            services,
            new HandlerRegistration(typeof(SlowHandler), "chat", null),
            new HandlerRegistration(typeof(OtherHandler), null, m => m.EventName.EndsWith("at", StringComparison.Ordinal)),
            new HandlerRegistration(typeof(ThirdHandler), null, null));

        await dispatcher.OnEventReceived(User, new WebStreamMessage("chat", null), CancellationToken.None);
        journal.Add("--");
        await dispatcher.OnEventReceived(User, new WebStreamMessage("CHAT", null), CancellationToken.None);
        journal.Add("--");
        await dispatcher.OnEventReceived(User, new WebStreamMessage("chatter", null), CancellationToken.None);

        Assert.Equal(
            ["name:done", "predicate:done", "all:done", "--", "all:done", "--", "all:done"],
            journal);
    }

    [Fact]
    public async Task EventDispatcher_ReceiveLogging_RunsFirstOnEveryEvent()
    {
        var journal = new List<string>();
        var services = new ServiceCollection().AddSingleton(new SlowHandler(journal, "h"));
        var provider = services.BuildServiceProvider();
        var logging = new JournalReceive(journal);
        var dispatcher = new EventDispatcher(provider, [new HandlerRegistration(typeof(SlowHandler), null, null)], logging);

        await dispatcher.OnEventReceived(User, new WebStreamMessage("e", null), CancellationToken.None);

        Assert.Equal(["log", "h:done"], journal);
    }

    [Fact]
    public async Task EventDispatcher_PassesTokenToHandlers()
    {
        var journal = new List<string>();
        var handler = new TokenHandler();
        var services = new ServiceCollection().AddSingleton(handler);
        var dispatcher = Dispatcher(services, new HandlerRegistration(typeof(TokenHandler), null, null));
        using var source = new CancellationTokenSource();

        await dispatcher.OnEventReceived(User, new WebStreamMessage("e", null), source.Token);

        Assert.Equal(source.Token, handler.Token);
        Assert.Empty(journal);
    }

    private class SlowHandler(List<string> journal, string name) : IReceiveEvent
    {
        public Task OnEventReceived(UserIdData userId, WebStreamMessage message) => Run();

        protected virtual async Task Run()
        {
            await Task.Delay(20);
            journal.Add($"{name}:done");
        }
    }

    private sealed class OtherHandler(List<string> journal, string name) : SlowHandler(journal, name);

    private sealed class ThirdHandler(List<string> journal, string name) : SlowHandler(journal, name);

    private sealed class FailingHandler(List<string> journal) : IReceiveEvent
    {
        public Task OnEventReceived(UserIdData userId, WebStreamMessage message)
        {
            journal.Add("failing");
            throw new InvalidOperationException("boom");
        }
    }

    private sealed class JournalReceive(List<string> journal) : IReceiveEvent
    {
        public Task OnEventReceived(UserIdData userId, WebStreamMessage message)
        {
            journal.Add("log");
            return Task.CompletedTask;
        }
    }

    private sealed class TokenHandler : IReceiveEvent
    {
        public CancellationToken Token { get; private set; }

        public Task OnEventReceived(UserIdData userId, WebStreamMessage message) => Task.CompletedTask;

        public Task OnEventReceived(UserIdData userId, WebStreamMessage message, CancellationToken cancellationToken)
        {
            Token = cancellationToken;
            return Task.CompletedTask;
        }
    }
}
