using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Encodings.Web;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Moq;
using TabTabGo.Core.Services;
using TabTabGo.WebStream.Model;
using TabTabGo.WebStream.Notification;
using TabTabGo.WebStream.Notification.Entities;
using TabTabGo.WebStream.Notification.Entities.Enums;
using TabTabGo.WebStream.Notification.Services;
using TabTabGo.WebStream.Notification.API.APIs;
using TabTabGo.WebStream.TestKit;

namespace TabTabGo.WebStream.Notification.API.Tests;

/// <summary>A delivery target for the host under test.</summary>
public sealed class Delivery : RecordingPushEvent;

/// <summary>The notification routes on a TestServer: test authentication, SQLite in memory, the real inbox over <c>TestWebStreamDbContext</c>.</summary>
public sealed class ApiHost : IAsyncDisposable
{
    public const string Alice = "7";
    public const string Bob = "8";
    public const string Tenant1 = "3";
    public const string Tenant2 = "4";

    private readonly WebApplication _app;

    private ApiHost(WebApplication app, SqliteFixture database)
    {
        _app = app;
        Database = database;
    }

    public SqliteFixture Database { get; }

    public IServiceProvider Services => _app.Services;

    public static async Task<ApiHost> StartAsync(
        Action<IServiceCollection, SqliteFixture>? before = null,
        Action<NotificationOptions>? options = null,
        bool mapRoutes = true)
    {
        var database = new SqliteFixture();
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Logging.ClearProviders();
        builder.Services.AddAuthentication("Test").AddScheme<AuthenticationSchemeOptions, TestAuthHandler>("Test", _ => { });
        builder.Services.AddAuthorization(o => o.AddPolicy("inbox", p => p.RequireClaim("inbox")));
        builder.Services.AddHttpContextAccessor();
        builder.Services.AddScoped<ISecurityService<int, int>>(sp =>
        {
            var accessor = sp.GetRequiredService<IHttpContextAccessor>();
            var security = new Mock<ISecurityService<int, int>>();
            security.Setup(s => s.GetUserId()).Returns(() => int.TryParse(accessor.HttpContext?.User.FindFirstValue("uid"), out var id) ? id : null);
            security.Setup(s => s.GetTenantId()).Returns(() => int.TryParse(accessor.HttpContext?.User.FindFirstValue("tid"), out var tenant) ? tenant : null);
            return security.Object;
        });
        builder.Services.AddDbContext<TestWebStreamDbContext>(o => o.UseSqlite(database.Connection));
        before?.Invoke(builder.Services, database);
        builder.Services.AddWebStream()
            .AddPushEvent<Delivery>()
            .AddNotifications(options)
            .UseEntityFrameworkCore<TestWebStreamDbContext>();
        var app = builder.Build();
        // what a host's exception handler does: the caller sees a 500 and never the exception message
        app.Use(async (context, next) =>
        {
            try
            {
                await next(context);
            }
            catch (Exception)
            {
                context.Response.StatusCode = StatusCodes.Status500InternalServerError;
            }
        });
        app.UseAuthentication();
        app.UseAuthorization();
        if (mapRoutes)
        {
            app.MapGroup("api/v1").MapNotificationsEndPoints<int, int>();
        }

        await app.StartAsync();
        return new ApiHost(app, database);
    }

    /// <summary>A client that is signed in as <paramref name="user"/> of <paramref name="tenant"/>; <c>null</c> sends no token.</summary>
    public HttpClient Client(string? user = Alice, string? tenant = Tenant1, bool inboxClaim = false)
    {
        var client = _app.GetTestClient();
        if (user is not null)
        {
            client.DefaultRequestHeaders.Add("X-Test-User", user);
            client.DefaultRequestHeaders.Add("X-Test-Tenant", tenant ?? string.Empty);
            if (inboxClaim)
            {
                client.DefaultRequestHeaders.Add("X-Test-Inbox", "yes");
            }
        }

        return client;
    }

    /// <summary>Stores one notification for a user and returns the message id.</summary>
    public Guid Seed(string user = Alice, string tenant = Tenant1, string eventName = "SendNotification",
        NotificationUserStatus status = NotificationUserStatus.Unread, DateTime? notified = null, DateTime? read = null)
    {
        using var context = Database.CreateContext();
        var message = new NotificationMessage { Id = Guid.NewGuid(), EventName = eventName, Message = "body" };
        context.Add(message);
        context.Add(new NotificationUser
        {
            NotificationMessageId = message.Id,
            UserId = user,
            TenantId = tenant,
            Status = status,
            NotifiedDateTime = notified ?? DateTime.UtcNow,
            ReadDateTime = read,
        });
        context.SaveChanges();
        return message.Id;
    }

    public List<NotificationUser> Rows()
    {
        using var context = Database.CreateContext();
        return [.. context.Set<NotificationUser>().IgnoreQueryFilters()];
    }

    public static async Task<JsonElement> Json(HttpResponseMessage response) =>
        await response.Content.ReadFromJsonAsync<JsonElement>();

    public async ValueTask DisposeAsync()
    {
        await _app.DisposeAsync();
        Database.Dispose();
    }

    private sealed class TestAuthHandler(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder)
        : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            if (!Request.Headers.TryGetValue("X-Test-User", out var user))
            {
                return Task.FromResult(AuthenticateResult.NoResult());
            }

            var claims = new List<Claim> { new("uid", user.ToString()), new("tid", Request.Headers["X-Test-Tenant"].ToString()) };
            if (Request.Headers.ContainsKey("X-Test-Inbox"))
            {
                claims.Add(new Claim("inbox", "yes"));
            }

            var ticket = new AuthenticationTicket(new ClaimsPrincipal(new ClaimsIdentity(claims, "Test")), "Test");
            return Task.FromResult(AuthenticateResult.Success(ticket));
        }
    }
}

/// <summary>A save boundary that records what the endpoints did, over the same context as the real one.</summary>
public sealed class SpyUnitOfWork(TestWebStreamDbContext context, SpyLog log) : INotificationUnitOfWork
{
    private Microsoft.EntityFrameworkCore.Storage.IDbContextTransaction? _transaction;

    public void SaveChanges() => context.SaveChanges();

    public Task SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        log.Calls.Add("save");
        return context.SaveChangesAsync(cancellationToken);
    }

    public async Task BeginTransactionAsync(CancellationToken cancellationToken = default)
    {
        log.Calls.Add("begin");
        _transaction = await context.Database.BeginTransactionAsync(cancellationToken);
    }

    public async Task CommitAsync(CancellationToken cancellationToken = default)
    {
        log.Calls.Add("commit");
        await context.SaveChangesAsync(cancellationToken);
        await _transaction!.CommitAsync(cancellationToken);
    }

    public async Task RollbackAsync(CancellationToken cancellationToken = default)
    {
        log.Calls.Add("rollback");
        if (_transaction is not null)
        {
            await _transaction.RollbackAsync(cancellationToken);
        }
    }
}

public sealed class SpyLog
{
    public List<string> Calls { get; } = [];
}
