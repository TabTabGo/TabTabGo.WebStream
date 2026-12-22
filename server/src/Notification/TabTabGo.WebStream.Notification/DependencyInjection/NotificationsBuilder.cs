using Microsoft.Extensions.DependencyInjection;

namespace TabTabGo.WebStream.Notification.DependencyInjection;

internal sealed class NotificationsBuilder(IWebStreamBuilder webStream) : IWebStreamNotificationsBuilder
{
    public IWebStreamBuilder WebStream { get; } = webStream;

    public IServiceCollection Services => WebStream.Services;
}
