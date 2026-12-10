using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using PMGM.Api.Modules.Authorization;

namespace PMGM.Api.Modules.Bootstrap;

/// <summary>
/// Read-only API for the uniquely registered initial-load Master. No ability
/// to open, close, import, apply, or change any institutional records.
/// Server-owned Master registration is intentionally absent by default,
/// therefore the endpoint rejects every request until securely configured.
/// </summary>
public static class InitialLoadWindowStatusEndpoints
{
    public static IEndpointRouteBuilder MapInitialLoadWindowStatusEndpoints(
        this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/api/platform/bootstrap/initial-load/status", GetStatusAsync)
            .WithTags("Bootstrap institucional — Carga inicial")
            .RequireAuthorization();
        return endpoints;
    }

    private static async Task<IResult> GetStatusAsync(
        HttpContext httpContext,
        IInstitutionalAccessService access,
        BootstrapDbContext db,
        IConfiguration configuration,
        CancellationToken cancellationToken)
    {
        httpContext.Response.Headers.CacheControl = "private, no-store";
        httpContext.Response.Headers.Pragma = "no-cache";

        // Explicitly require validated Bearer auth. A principal from another
        // provider or a raw user-supplied "iss" header is not an auth result.
        var auth = await httpContext.AuthenticateAsync(JwtBearerDefaults.AuthenticationScheme);
        if (!auth.Succeeded || auth.Principal is null ||
            !IsRegisteredMaster(auth.Principal, access, configuration))
            return Results.Forbid();

        var snapshot = await InitialLoadWindowStatusReader.ReadAsync(db, cancellationToken);
        return Results.Ok(snapshot);
    }

    /// <summary>
    /// Only call this helper with a ClaimsPrincipal from validated JWT bearer
    /// authentication, never a manually constructed principal from HTTP input.
    /// </summary>
    public static bool IsRegisteredMaster(
        ClaimsPrincipal? validatedJwtPrincipal,
        IInstitutionalAccessService? access,
        IConfiguration? configuration)
        => EvaluateMaster(validatedJwtPrincipal, access, configuration) == "MASTER_VERIFIED";

    /// <summary>
    /// Same decision as <see cref="IsRegisteredMaster"/> but returns a stable,
    /// secret-free reason code (never a configured value) so the operator can
    /// tell WHY the Master was refused.
    /// </summary>
    public static string EvaluateMaster(
        ClaimsPrincipal? validatedJwtPrincipal,
        IInstitutionalAccessService? access,
        IConfiguration? configuration)
    {
        if (configuration is null || validatedJwtPrincipal is null)
            return "AUTHENTICATION_REQUIRED";

        // Authority MUST already be configured in the JWT middleware. The
        // token issuer must match the expected public issuer exactly: the
        // optional Authentication:Issuer when the middleware reaches the IdP
        // through an internal backchannel URL (Authority) while tokens carry
        // the public issuer (#1010); otherwise Authority itself. It must also
        // match the Master registration exactly.
        var authority = configuration["Authentication:Authority"];
        var configuredIssuer = configuration["Authentication:Issuer"];
        var expectedIssuer = string.IsNullOrWhiteSpace(configuredIssuer)
            ? authority
            : configuredIssuer;
        var issuerClaims = validatedJwtPrincipal.FindAll("iss")
            .Select(x => x.Value).ToArray();
        if (string.IsNullOrWhiteSpace(authority)) return "AUTHORITY_NOT_CONFIGURED";
        if (issuerClaims.Length != 1 ||
            !string.Equals(expectedIssuer, issuerClaims[0], StringComparison.Ordinal))
            return "AUTHORITY_ISSUER_MISMATCH";

        var registration = new InitialLoadMasterIdentityPolicy.TrustedMasterRegistration(
            configuration["InitialLoad:MasterSubject"],
            configuration["InitialLoad:MasterIssuer"]);
        return InitialLoadMasterIdentityPolicy.Verify(
            validatedJwtPrincipal, access, issuerClaims[0], registration).Code;
    }

    /// <summary>
    /// 403 for a refused Master. The reason code is revealed ONLY to an
    /// authenticated platform super administrator (the intended Master
    /// operator); everyone else gets the bare 403 without configuration hints.
    /// </summary>
    public static IResult ForbidMaster(
        ClaimsPrincipal? validatedJwtPrincipal,
        IInstitutionalAccessService? access,
        IConfiguration? configuration)
    {
        if (validatedJwtPrincipal?.Identity?.IsAuthenticated == true && access is not null &&
            access.IsPlatformSuperAdmin(validatedJwtPrincipal))
        {
            var code = EvaluateMaster(validatedJwtPrincipal, access, configuration);
            if (code != "MASTER_VERIFIED")
                return Results.Json(new { code }, statusCode: StatusCodes.Status403Forbidden);
        }
        return Results.Forbid();
    }
}
