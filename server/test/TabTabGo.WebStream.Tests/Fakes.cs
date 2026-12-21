using TabTabGo.WebStream.Model;
using TabTabGo.WebStream.Services.Contract;
using TabTabGo.WebStream.TestKit;

namespace TabTabGo.WebStream.Tests;

/// <summary>An ordered record of what the fakes did, shared through DI.</summary>
public sealed class Journal : List<string>;

public sealed class DeliveryA(Journal journal) : RecordingPushEvent("deliveryA", journal);

public sealed class DeliveryB(Journal journal) : RecordingPushEvent("deliveryB", journal);

public sealed class OriginA(Journal journal) : RecordingPushEvent("originA", journal);

public sealed class OriginB(Journal journal) : RecordingPushEvent("originB", journal);

public sealed class ManagerA : RecordingConnectionManager;

public sealed class ManagerB : RecordingConnectionManager;

public sealed class SourceA() : InMemoryUserConnections(("a1", UserIdData.From("alice", "t1")), ("a2", UserIdData.From("alice", "t1")));

public sealed class SourceB() : InMemoryUserConnections(("a2", UserIdData.From("alice", "t1")), ("b1", UserIdData.From("bob", "t1")));

public sealed class HandlerA(Journal journal) : IReceiveEvent
{
    public Task OnEventReceived(UserIdData userId, WebStreamMessage message)
    {
        journal.Add($"A:{message.EventName}");
        return Task.CompletedTask;
    }
}

public sealed class HandlerB(Journal journal) : IReceiveEvent
{
    public Task OnEventReceived(UserIdData userId, WebStreamMessage message)
    {
        journal.Add($"B:{message.EventName}");
        return Task.CompletedTask;
    }
}
