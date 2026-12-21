using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using TabTabGo.WebStream.MessageStorage;
using TabTabGo.WebStream.MessageStorage.DependencyInjection;
using TabTabGo.WebStream.MessageStorage.Services;

namespace Microsoft.Extensions.DependencyInjection;

/// <summary>Setup of connection and message storage on the WebStream builder.</summary>
public static class MessageStorageWebStreamBuilderExtensions
{
    /// <summary>
    /// Stores the connections of the users (and, with <see cref="MessageStorageOptions.PersistMessages"/>, the pushed
    /// messages). Choose the store on the returned builder, for example <c>UseEntityFrameworkCore&lt;TContext&gt;()</c>.
    /// Safe to call twice.
    /// </summary>
    /// <param name="builder">The WebStream builder.</param>
    /// <param name="configure">Optional code settings; applied after <c>WebStream:MessageStorage</c>, so code wins.</param>
    public static IWebStreamMessageStorageBuilder AddMessageStorage(
        this IWebStreamBuilder builder,
        Action<MessageStorageOptions>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(builder);

        var options = builder.Services.AddOptions<MessageStorageOptions>();
        if (builder.Configuration is not null)
        {
            options.Bind(builder.Configuration.GetSection(MessageStorageOptions.SectionName));
        }

        if (configure is not null)
        {
            options.Configure(configure);
        }

        options.ValidateOnStart();
        builder.Services.TryAddEnumerable(
            ServiceDescriptor.Singleton<IValidateOptions<MessageStorageOptions>, MessageStorageOptionsValidator>());
        builder.Services.TryAddScoped<IUserConnectionMaintenance, UserConnectionMaintenance>();

        builder
            .AddConnectionManager<StorageConnectionManager>()
            .AddUserConnections<StorageUserConnections>()
            .AddOriginPushEvent<MessagePersister>();

        return new MessageStorageBuilder(builder);
    }
}
