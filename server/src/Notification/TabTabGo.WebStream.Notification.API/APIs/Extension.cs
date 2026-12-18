using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using TabTabGo.Core.Models;
using TabTabGo.Core.Services;
using TabTabGo.WebStream.Model;
using TabTabGo.WebStream.Notification.DTOs;
using TabTabGo.WebStream.Notification.Module;
using TabTabGo.WebStream.Notification.Repository;
using TabTabGo.WebStream.Notification.Services;

namespace TabTabGo.WebStream.Notification.API.APIs;

/// <summary>The notification inbox routes of the signed-in user.</summary>
public static class Extension
{
    private const string InvalidRequestCode = "InvalidRequest";

    /// <summary>
    /// Maps the notification routes: <c>GET notifications</c>, <c>GET notifications/{id}</c>, <c>POST notifications/{id}/read</c>,
    /// <c>POST notifications/read</c> and its alias <c>POST notifications/read/all</c>. Every route requires authorization
    /// (<see cref="NotificationOptions.AuthorizationPolicy"/> when set). The user and tenant come only from
    /// <see cref="ISecurityService{TUserKey, TTenantKey}"/>; a <see cref="NotificationRequestException"/> is answered with 400 and a
    /// <see cref="NotificationApiError"/>. Writes save through <see cref="INotificationUnitOfWork"/>.
    /// </summary>
    /// <param name="endpointRouteBuilder">The route builder or group to map on.</param>
    public static IEndpointRouteBuilder MapNotificationsEndPoints<TUserKey, TTenantKey>(
        this IEndpointRouteBuilder endpointRouteBuilder)
        where TUserKey : struct where TTenantKey : struct
    {
        ArgumentNullException.ThrowIfNull(endpointRouteBuilder);

        var policy = endpointRouteBuilder.ServiceProvider.GetRequiredService<IOptions<NotificationOptions>>().Value.AuthorizationPolicy;
        var group = endpointRouteBuilder.MapGroup("notifications").WithTags("Notification");
        _ = policy is null ? group.RequireAuthorization() : group.RequireAuthorization(policy);
        group.AddEndpointFilter(async (context, next) =>
        {
            try
            {
                return await next(context);
            }
            catch (NotificationRequestException exception)
            {
                return TypedResults.BadRequest(new NotificationApiError(exception.Message, InvalidRequestCode));
            }
        });

        group.MapGet(string.Empty, Search<TUserKey, TTenantKey>)
            .WithName("SearchNotificationMessages")
            .WithSummary("Search the notifications of the signed-in user")
            .Produces<NotificationApiError>(StatusCodes.Status400BadRequest);

        group.MapGet("{notificationMessageId:guid}", Get<TUserKey, TTenantKey>)
            .WithName("GetNotificationMessage")
            .WithSummary("Get one notification of the signed-in user");

        group.MapPost("{notificationMessageId:guid}/read", Read<TUserKey, TTenantKey>)
            .WithName("ReadNotificationMessage")
            .WithSummary("Mark one notification as read; repeating it keeps the first read time");

        group.MapPost("read", ReadAllNoContent<TUserKey, TTenantKey>)
            .WithName("ReadAllNotificationMessages")
            .WithSummary("Mark every notification of the signed-in user as read");

        // kept for clients written against the earlier route
        group.MapPost("read/all", ReadAllOk<TUserKey, TTenantKey>)
            .WithName("ReadAllNotificationMessagesAlias")
            .WithSummary("Alias of POST notifications/read");

        return endpointRouteBuilder;
    }

    private static UserIdData? Caller<TUserKey, TTenantKey>(ISecurityService<TUserKey, TTenantKey> security)
        where TUserKey : struct where TTenantKey : struct
    {
        var userId = security.GetUserId()?.ToString();
        return string.IsNullOrEmpty(userId) ? null : UserIdData.From(userId, security.GetTenantId()?.ToString());
    }

    private static async Task<Results<Ok<PageList<NotificationMessageDto>>, UnauthorizedHttpResult>> Search<TUserKey, TTenantKey>(
        [FromServices] INotificationServices<UserIdData> service,
        [FromServices] ISecurityService<TUserKey, TTenantKey> security,
        [AsParameters] UserNotificationFilter filter,
        [AsParameters] NotificationPageQuery page,
        CancellationToken cancellationToken)
        where TUserKey : struct where TTenantKey : struct
    {
        if (Caller(security) is not { } caller)
        {
            return TypedResults.Unauthorized();
        }

        var result = await service.GetUserNotifications(caller, filter, page.ToRequest(), cancellationToken);
        return TypedResults.Ok(new PageList<NotificationMessageDto>(
            result.Items.Select(NotificationMessageDto.Map).ToArray(), result.TotalItems, result.PageSize, result.PageNumber));
    }

    private static async Task<Results<Ok<NotificationMessageDto>, NotFound, UnauthorizedHttpResult>> Get<TUserKey, TTenantKey>(
        [FromServices] INotificationUserRepository repository,
        [FromServices] ISecurityService<TUserKey, TTenantKey> security,
        Guid notificationMessageId,
        CancellationToken cancellationToken)
        where TUserKey : struct where TTenantKey : struct
    {
        if (Caller(security) is not { } caller)
        {
            return TypedResults.Unauthorized();
        }

        var row = await repository.GetByUserIdAndNotificationIdAsync(caller, notificationMessageId, cancellationToken);
        return row is null ? TypedResults.NotFound() : TypedResults.Ok(NotificationMessageDto.Map(row));
    }

    private static async Task<Results<Ok<NotificationMessageDto>, NotFound, UnauthorizedHttpResult>> Read<TUserKey, TTenantKey>(
        [FromServices] INotificationUserRepository repository,
        [FromServices] INotificationServices<UserIdData> service,
        [FromServices] INotificationUnitOfWork unitOfWork,
        [FromServices] ISecurityService<TUserKey, TTenantKey> security,
        Guid notificationMessageId,
        CancellationToken cancellationToken)
        where TUserKey : struct where TTenantKey : struct
    {
        if (Caller(security) is not { } caller)
        {
            return TypedResults.Unauthorized();
        }

        await unitOfWork.BeginTransactionAsync(cancellationToken);
        try
        {
            var row = await repository.GetByUserIdAndNotificationIdAsync(caller, notificationMessageId, cancellationToken);
            if (row is null)
            {
                await unitOfWork.RollbackAsync(cancellationToken);
                return TypedResults.NotFound();
            }

            await service.ReadNotification(row, cancellationToken);
            await unitOfWork.CommitAsync(cancellationToken);
            return TypedResults.Ok(NotificationMessageDto.Map(row));
        }
        catch
        {
            await unitOfWork.RollbackAsync(CancellationToken.None);
            throw;
        }
    }

    private static async Task<Results<NoContent, UnauthorizedHttpResult>> ReadAllNoContent<TUserKey, TTenantKey>(
        [FromServices] INotificationServices<UserIdData> service,
        [FromServices] INotificationUnitOfWork unitOfWork,
        [FromServices] ISecurityService<TUserKey, TTenantKey> security,
        CancellationToken cancellationToken)
        where TUserKey : struct where TTenantKey : struct =>
        await ReadAll(service, unitOfWork, security, cancellationToken) ? TypedResults.NoContent() : TypedResults.Unauthorized();

    private static async Task<Results<Ok, UnauthorizedHttpResult>> ReadAllOk<TUserKey, TTenantKey>(
        [FromServices] INotificationServices<UserIdData> service,
        [FromServices] INotificationUnitOfWork unitOfWork,
        [FromServices] ISecurityService<TUserKey, TTenantKey> security,
        CancellationToken cancellationToken)
        where TUserKey : struct where TTenantKey : struct =>
        await ReadAll(service, unitOfWork, security, cancellationToken) ? TypedResults.Ok() : TypedResults.Unauthorized();

    // false when nobody is signed in
    private static async Task<bool> ReadAll<TUserKey, TTenantKey>(
        INotificationServices<UserIdData> service,
        INotificationUnitOfWork unitOfWork,
        ISecurityService<TUserKey, TTenantKey> security,
        CancellationToken cancellationToken)
        where TUserKey : struct where TTenantKey : struct
    {
        if (Caller(security) is not { } caller)
        {
            return false;
        }

        await unitOfWork.BeginTransactionAsync(cancellationToken);
        try
        {
            await service.ReadAllNotifications(caller, cancellationToken);
            await unitOfWork.CommitAsync(cancellationToken);
            return true;
        }
        catch
        {
            await unitOfWork.RollbackAsync(CancellationToken.None);
            throw;
        }
    }
}
