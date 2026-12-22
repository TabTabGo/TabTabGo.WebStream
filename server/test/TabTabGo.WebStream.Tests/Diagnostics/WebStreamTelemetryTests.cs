using System.Diagnostics;
using System.Diagnostics.Metrics;
using Microsoft.Extensions.DependencyInjection;
using TabTabGo.WebStream.DependencyInjection;
using TabTabGo.WebStream.Diagnostics;
using TabTabGo.WebStream.Model;
using TabTabGo.WebStream.Pipeline;
using TabTabGo.WebStream.TestKit;

namespace TabTabGo.WebStream.Tests.Diagnostics;

[Collection(TelemetryCollection.Name)]
public class WebStreamTelemetryTests
{
    private static readonly UserIdData User = UserIdData.From("u1", "t1");

    [Fact]
    public void Names_AreTheSameForTheMeterAndTheActivitySource()
    {
        Assert.Equal("TabTabGo.WebStream", WebStreamTelemetry.Name);
        Assert.Equal(WebStreamTelemetry.Name, WebStreamTelemetry.Source.Name);
    }

    [Fact]
    public async Task Push_Success_CountsAndStartsASpan()
    {
        using var capture = new Capture();
        var pipeline = new PushPipeline([], [new RecordingPushEvent()]);

        await pipeline.PushAsync("c1", new WebStreamMessage("invoice.paid", null));

        Assert.Equal(["webstream.push.count:success:1"], capture.Measurements);
        var span = Assert.Single(capture.Activities);
        Assert.Equal("webstream.push", span.OperationName);
        Assert.Equal("invoice.paid", span.GetTagItem("webstream.event_name"));
        Assert.NotEqual(ActivityStatusCode.Error, span.Status);
    }

    [Fact]
    public async Task Push_Failure_CountsFailureAndMarksTheSpanAsError()
    {
        using var capture = new Capture();
        var pipeline = new PushPipeline([], [new RecordingPushEvent { Failure = new InvalidOperationException("x") }]);

        await Assert.ThrowsAsync<InvalidOperationException>(() => pipeline.PushToUserAsync(User, new WebStreamMessage("e", null)));

        Assert.Equal(["webstream.push.count:failure:1"], capture.Measurements);
        Assert.Equal(ActivityStatusCode.Error, Assert.Single(capture.Activities).Status);
    }

    [Fact]
    public async Task ClientEvent_Handled_IgnoredAndFailed_AreCountedByOutcome()
    {
        var journal = new Journal();
        var services = new ServiceCollection();
        services.AddSingleton(journal);
        services.AddSingleton<HandlerA>();
        services.AddSingleton<ThrowingHandler>();
        var provider = services.BuildServiceProvider();
        var dispatcher = new EventDispatcher(
            provider,
            [
                new HandlerRegistration(typeof(HandlerA), "handled", null),
                new HandlerRegistration(typeof(ThrowingHandler), "boom", null),
            ]);
        using var capture = new Capture();

        await dispatcher.OnEventReceived(User, new WebStreamMessage("handled", null), CancellationToken.None);
        await dispatcher.OnEventReceived(User, new WebStreamMessage("nobody", null), CancellationToken.None);
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => dispatcher.OnEventReceived(User, new WebStreamMessage("boom", null), CancellationToken.None));

        Assert.Equal(
            ["webstream.client_event.count:handled:1", "webstream.client_event.count:ignored:1", "webstream.client_event.count:failure:1"],
            capture.Measurements);
        Assert.Equal(3, capture.Activities.Count);
        Assert.All(capture.Activities, span => Assert.Equal("webstream.client_event", span.OperationName));
        Assert.Equal(ActivityStatusCode.Error, capture.Activities[2].Status);
    }

    private sealed class ThrowingHandler : TabTabGo.WebStream.Services.Contract.IReceiveEvent
    {
        public Task OnEventReceived(UserIdData userId, WebStreamMessage message) =>
            throw new InvalidOperationException("handler failed");
    }

    /// <summary>Listens to the WebStream meter and activity source for the lifetime of a test.</summary>
    private sealed class Capture : IDisposable
    {
        private readonly MeterListener _meters = new();
        private readonly ActivityListener _activities;

        public Capture()
        {
            _meters.InstrumentPublished = (instrument, listener) =>
            {
                // only the two counters this class asserts on; other instruments (connection.active) carry no outcome tag
                if (instrument.Meter.Name == WebStreamTelemetry.Name
                    && instrument.Name is "webstream.push.count" or "webstream.client_event.count")
                {
                    listener.EnableMeasurementEvents(instrument);
                }
            };
            _meters.SetMeasurementEventCallback<long>((instrument, value, tags, _) =>
            {
                var outcome = tags.ToArray().FirstOrDefault(tag => tag.Key == WebStreamTelemetry.OutcomeTag).Value;
                if (outcome is not null)
                {
                    Measurements.Add($"{instrument.Name}:{outcome}:{value}");
                }
            });
            _meters.Start();

            _activities = new ActivityListener
            {
                ShouldListenTo = source => source.Name == WebStreamTelemetry.Name,
                Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded,
                ActivityStopped = Activities.Add,
            };
            ActivitySource.AddActivityListener(_activities);
        }

        public List<string> Measurements { get; } = [];

        public List<Activity> Activities { get; } = [];

        public void Dispose()
        {
            _meters.Dispose();
            _activities.Dispose();
        }
    }
}
