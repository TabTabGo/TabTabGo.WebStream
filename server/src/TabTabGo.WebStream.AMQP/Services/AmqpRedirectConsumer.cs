using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using TabTabGo.WebStream.AMQP.Transport;

namespace TabTabGo.WebStream.AMQP.Services;

/// <summary>Receives the redirected pushes of the other instances and delivers them locally.</summary>
internal sealed class AmqpRedirectConsumer(
    IServiceScopeFactory scopeFactory,
    IAmqpTransport transport,
    IOptions<AmqpRedirectOptions> options,
    TimeProvider timeProvider,
    ILogger<AmqpRedirectConsumer>? logger = null) : BackgroundService
{
    protected override Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _ = (scopeFactory, transport, options, timeProvider, logger); // TODO: red stub
        return Task.CompletedTask;
    }
}
