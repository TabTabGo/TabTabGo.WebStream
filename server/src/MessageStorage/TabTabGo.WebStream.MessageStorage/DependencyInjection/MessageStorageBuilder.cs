using Microsoft.Extensions.DependencyInjection;

namespace TabTabGo.WebStream.MessageStorage.DependencyInjection;

internal sealed class MessageStorageBuilder(IWebStreamBuilder webStream) : IWebStreamMessageStorageBuilder
{
    public IWebStreamBuilder WebStream { get; } = webStream;

    public IServiceCollection Services => WebStream.Services;
}
