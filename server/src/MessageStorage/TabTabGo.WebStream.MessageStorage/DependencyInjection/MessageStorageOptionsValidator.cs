using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using TabTabGo.Core.Data;
using TabTabGo.WebStream.MessageStorage.Repository;
using TabTabGo.WebStream.MessageStorage.Services;

namespace TabTabGo.WebStream.MessageStorage.DependencyInjection;

/// <summary>Checks at host start that a store was chosen and that the unit of work exists; names the missing call.</summary>
internal sealed class MessageStorageOptionsValidator(IServiceProviderIsService isService) : IValidateOptions<MessageStorageOptions>
{
    public ValidateOptionsResult Validate(string? name, MessageStorageOptions options)
    {
        var failures = new List<string>();
        if (!isService.IsService(typeof(IUnitOfWork)))
        {
            failures.Add("Message storage needs an IUnitOfWork (TabTabGo.Data.EF): register it before the host starts.");
        }

        if (!isService.IsService(typeof(IUserConnectionRepository)))
        {
            failures.Add(
                "Message storage has no store. Call UseEntityFrameworkCore<TContext>() on the builder returned by "
                + "AddMessageStorage(), or register an IUserConnectionRepository.");
        }

        if (options.PersistMessages)
        {
            if (!isService.IsService(typeof(IMessageRepository)))
            {
                failures.Add("PersistMessages is set but no IMessageRepository is registered (UseEntityFrameworkCore<TContext>()).");
            }

            if (!isService.IsService(typeof(IUserStreamStorageMessageRepository)))
            {
                failures.Add("PersistMessages is set but no IUserStreamStorageMessageRepository is registered (UseEntityFrameworkCore<TContext>()).");
            }
        }

        return failures.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(failures);
    }
}
