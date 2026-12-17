using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using TabTabGo.WebStream.AMQP;
using TabTabGo.WebStream.AMQP.Options;
using TabTabGo.WebStream.AMQP.Services;
using TabTabGo.WebStream.AMQP.Transport;

namespace Microsoft.Extensions.DependencyInjection;

/// <summary>Adds the AMQP 1.0 redirect between host instances to WebStream.</summary>
public static class AmqpWebStreamBuilderExtensions
{
    /// <summary>
    /// Forwards every push to the other instances through an AMQP 1.0 broker and delivers the pushes of the other instances
    /// locally. A push is forwarded once, where it is made (an origin step); a forwarded push is delivered through
    /// <c>ILocalPushEvent</c> only, so it is never stored or forwarded again. The broker topology (the fan-out address and one
    /// queue per instance) belongs to the host. Safe to call twice.
    /// </summary>
    /// <param name="builder">The WebStream builder.</param>
    /// <param name="configure">Optional code settings; applied after <c>WebStream:Amqp</c>, so code wins. Do not put secrets here.</param>
    public static IWebStreamBuilder AddAmqpRedirect(this IWebStreamBuilder builder, Action<AmqpRedirectOptions>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(builder);
        var services = builder.Services;

        var options = services.AddOptions<AmqpRedirectOptions>();
        if (builder.Configuration is not null)
        {
            options.Bind(builder.Configuration.GetSection(AmqpRedirectOptions.SectionName));
        }

        if (configure is not null)
        {
            options.Configure(configure);
        }

        options.PostConfigure(o =>
        {
            if (string.IsNullOrWhiteSpace(o.InstanceId))
            {
                o.InstanceId = $"{Environment.MachineName}-{Guid.NewGuid().ToString("N")[..8]}";
            }
        });
        options.ValidateOnStart();
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IValidateOptions<AmqpRedirectOptions>, AmqpRedirectOptionsValidator>());
        services.TryAddSingleton<IAmqpTransport, AmqpNetLiteTransport>();
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IHostedService, AmqpRedirectConsumer>());
        return builder.AddOriginPushEvent<AmqpPushRedirect>();
    }
}
