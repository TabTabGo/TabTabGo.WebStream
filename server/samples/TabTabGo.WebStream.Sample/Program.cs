using Microsoft.AspNetCore.Authentication;
using Microsoft.EntityFrameworkCore;
using TabTabGo.Core.Services;
using TabTabGo.WebStream.Model;
using TabTabGo.WebStream.Notification.API.APIs;
using TabTabGo.WebStream.Notification.Services;
using TabTabGo.WebStream.SignalR.Hub;
using TabTabGo.WebStream.Sample;

var builder = WebApplication.CreateBuilder(args);
if (!builder.Environment.IsDevelopment())
{
    throw new InvalidOperationException("The sample trusts its caller; run it in Development only.");
}

// The sample's own throw-away database. Secrets (a broker password, a real connection string) belong in user-secrets or the
// environment, never in a file of this project.
builder.Services.AddDbContext<SampleDbContext>(options =>
    options.UseSqlite(builder.Configuration.GetConnectionString("Sample") ?? "Data Source=webstream-sample.db"));
builder.Services.AddHttpContextAccessor();
builder.Services.AddOpenApi();
builder.Services.AddAuthentication(SampleAuthenticationHandler.Scheme)
    .AddScheme<AuthenticationSchemeOptions, SampleAuthenticationHandler>(SampleAuthenticationHandler.Scheme, _ => { });
builder.Services.AddAuthorization();
builder.Services.AddScoped<ISecurityService<Guid, Guid>, SampleSecurityService>();

// One call per package; each adds its own part and the builder keeps them together.
var webStream = builder.Services.AddWebStream(builder.Configuration.GetSection("WebStream"));
// message storage first: connection managers run in registration order, so the HandShake is sent after the connection is stored
webStream.AddMessageStorage().UseEntityFrameworkCore<SampleDbContext>();
webStream.AddSignalR<Guid, Guid>(hub => hub.SendHandshake = true);
webStream.AddEventHandler<SampleChatHandler>("chat");
webStream.AddNotifications().UseEntityFrameworkCore<SampleDbContext>();

// With a broker: set WebStream:Amqp (host, addresses; the password through user-secrets) and add
// webStream.AddAmqpRedirect();

var app = builder.Build();
using (var scope = app.Services.CreateScope())
{
    // The sample creates its own local file; a real host generates a migration for the tables instead.
    scope.ServiceProvider.GetRequiredService<SampleDbContext>().Database.EnsureCreated();
}

app.MapOpenApi(); // the sample runs in Development only (guarded above)
app.UseAuthentication();
app.UseAuthorization();
app.MapWebStreamHub<Guid, Guid>("api/v1/web-stream-hub");
app.MapGroup("api/v1").MapNotificationsEndPoints<Guid, Guid>();
app.MapPost("api/v1/sample/notify", async (
        string text,
        ISecurityService<Guid, Guid> security,
        ISendNotification notifications,
        CancellationToken cancellationToken) =>
    {
        await notifications.SendNotification(
            UserIdData.From(security.GetUserId()!.Value.ToString(), security.GetTenantId()?.ToString()), new { text }, cancellationToken);
        return Results.NoContent();
    })
    .RequireAuthorization();
app.Run();

/// <summary>Lets the integration tests start the sample through <c>WebApplicationFactory</c>.</summary>
public partial class Program;
