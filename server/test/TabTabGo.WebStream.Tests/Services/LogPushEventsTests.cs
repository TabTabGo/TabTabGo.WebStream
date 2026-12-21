using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Testing;
using TabTabGo.WebStream.Model;
using TabTabGo.WebStream.Services.PushEventsServices;

namespace TabTabGo.WebStream.Tests.Services;

public class LogPushEventsTests
{
    private const string Secret = "payload-with-personal-data";
    private static readonly UserIdData User = UserIdData.From("u1", "t1");

    private static WebStreamMessage Message() => new("invoice.paid", Secret);

    [Fact]
    public async Task LogPushes_DefaultDoesNotLogPayload()
    {
        var logger = new FakeLogger();
        var log = new LogPushEvents(logger);

        await log.PushAsync(["c1", "c2"], Message());
        await log.PushAsync("c1", Message());
        await log.PushToUserAsync([User, User], Message());
        await log.PushToUserAsync(User, Message());

        Assert.Equal(4, logger.Collector.Count);
        Assert.All(logger.Collector.GetSnapshot(), record =>
        {
            Assert.Equal(LogLevel.Debug, record.Level);
            Assert.DoesNotContain(Secret, record.Message);
            Assert.Contains("invoice.paid", record.Message);
        });
    }

    [Fact]
    public async Task LogPushes_ReportsTargetCount()
    {
        var logger = new FakeLogger();
        var log = new LogPushEvents(logger);

        await log.PushAsync(["c1", "c2", "c3"], Message());
        await log.PushToUserAsync([User, UserIdData.From("u2", "t1")], Message());

        var records = logger.Collector.GetSnapshot();
        Assert.Contains("3", records[0].Message);
        Assert.Contains("2", records[1].Message);
    }

    [Fact]
    public async Task LogPushes_WithLogPayloads_IncludesPayload()
    {
        var logger = new FakeLogger();
        var log = new LogPushEvents(logger, logPayloads: true);

        await log.PushAsync("c1", Message());

        var record = Assert.Single(logger.Collector.GetSnapshot());
        Assert.Equal(LogLevel.Debug, record.Level);
        Assert.Contains(Secret, record.Message);
    }
}
