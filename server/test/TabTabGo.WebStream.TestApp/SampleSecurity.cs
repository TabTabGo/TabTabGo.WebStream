using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;
using TabTabGo.Core;
using TabTabGo.Core.Entities;
using TabTabGo.Core.Services;

namespace TabTabGo.WebStream.TestApp;

/// <summary>
/// Sign-in for the sample only: the caller names itself with <c>X-Sample-User</c> / <c>X-Sample-Tenant</c> (or the same names as
/// query values <c>sampleUser</c> / <c>sampleTenant</c>, because a browser WebSocket cannot send headers). It trusts the caller,
/// so the sample refuses to start outside Development. A real host uses its own identity provider.
/// </summary>
public sealed class SampleAuthenticationHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public new const string Scheme = "Sample";

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var user = Value("X-Sample-User", "sampleUser");
        var tenant = Value("X-Sample-Tenant", "sampleTenant");
        if (!Guid.TryParse(user, out _) || !Guid.TryParse(tenant, out _))
        {
            return Task.FromResult(AuthenticateResult.NoResult());
        }

        var identity = new ClaimsIdentity([new Claim("user", user), new Claim("tenant", tenant)], Scheme);
        return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), Scheme)));
    }

    private string Value(string header, string query) =>
        Request.Headers.TryGetValue(header, out var fromHeader) ? fromHeader.ToString() : Request.Query[query].ToString();
}

/// <summary>
/// Reads the signed-in user and tenant from the current request. WebStream uses only the two ids and
/// <c>IsAuthenticated</c>; the rest of the Core interface is not needed by the sample.
/// </summary>
public sealed class SampleSecurityService(IHttpContextAccessor accessor) : ISecurityService<Guid, Guid>
{
    public Guid? GetUserId() => Read("user");

    public Guid? GetTenantId() => Read("tenant");

    public bool IsAuthenticated() => GetUserId() is not null;

    public IUser<Guid> GetUser() => throw Unused();

    public ITenant<Guid> GetTenant() => throw Unused();

    public bool IsAuthorized(string roles) => throw Unused();

    public void ResetPermissions() => throw Unused();

    public string GetUsername() => throw Unused();

    public string GetEmail() => throw Unused();

    public string GetFullName() => throw Unused();

    public bool IsInRole(string role) => throw Unused();

    public bool IsInRoles(params string[] roles) => throw Unused();

    public bool IsInAnyRole(params string[] roles) => throw Unused();

    public bool IsInTenant(int tenantId) => throw Unused();

    public bool IsInTenantWithRole(int instance, string role) => throw Unused();

    public List<string> GetRoles() => throw Unused();

    public IDictionary<string, Dictionary<string, List<int>>> GetRolePermissions() => throw Unused();

    public Dictionary<string, IList<int>?> GetPermissions() => throw Unused();

    public long GetPermissions(Entity entityType) => throw Unused();

    public string GetTenantCode() => throw Unused();

    public Dictionary<Guid, List<string>> GetUserTenantsAndRoles() => throw Unused();

    private static NotSupportedException Unused() => new("The sample implements only what WebStream reads.");

    private Guid? Read(string claim) =>
        Guid.TryParse(accessor.HttpContext?.User.FindFirstValue(claim), out var id) ? id : null;
}
