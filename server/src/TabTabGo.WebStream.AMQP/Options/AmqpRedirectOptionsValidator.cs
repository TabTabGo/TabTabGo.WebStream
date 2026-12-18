using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace TabTabGo.WebStream.AMQP.Options;

/// <summary>Checks the redirect settings at host start; every message names the setting to fix.</summary>
internal sealed class AmqpRedirectOptionsValidator(IHostEnvironment? environment = null) : IValidateOptions<AmqpRedirectOptions>
{
    public ValidateOptionsResult Validate(string? name, AmqpRedirectOptions options)
    {
        var failures = new List<string>();
        if (string.IsNullOrWhiteSpace(options.Host))
        {
            failures.Add("WebStream:Amqp:Host is required.");
        }

        if (options.Port is < 1 or > 65535)
        {
            failures.Add("WebStream:Amqp:Port must be between 1 and 65535.");
        }

        if (!options.UseTls && environment?.IsDevelopment() != true)
        {
            failures.Add("WebStream:Amqp:UseTls may be turned off only in the Development environment.");
        }

        if (string.IsNullOrWhiteSpace(options.SharedSecret) && environment?.IsDevelopment() != true)
        {
            failures.Add(
                "WebStream:Amqp:SharedSecret is required outside the Development environment: set it from the secret store "
                + "(WebStream__Amqp__SharedSecret), and add a broker ACL on the publish address.");
        }

        if (string.IsNullOrWhiteSpace(options.PublishAddress))
        {
            failures.Add("WebStream:Amqp:PublishAddress is required.");
        }

        if (options.Consume && string.IsNullOrWhiteSpace(options.ConsumeAddress))
        {
            failures.Add("WebStream:Amqp:ConsumeAddress is required while WebStream:Amqp:Consume is true (set Consume to false for a publish-only host).");
        }

        if (options.MaxDeliveryAttempts < 1)
        {
            failures.Add("WebStream:Amqp:MaxDeliveryAttempts must be at least 1.");
        }

        if (options.PrefetchCount < 1)
        {
            failures.Add("WebStream:Amqp:PrefetchCount must be at least 1.");
        }

        if (options.ReconnectMaxDelay < TimeSpan.FromSeconds(1) || options.SendTimeout <= TimeSpan.Zero)
        {
            failures.Add("WebStream:Amqp:ReconnectMaxDelay must be at least 1 second and SendTimeout greater than zero.");
        }

        return failures.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(failures);
    }
}
