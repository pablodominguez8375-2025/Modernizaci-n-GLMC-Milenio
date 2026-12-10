using PMGM.Api.Modules.Authorization;
using Microsoft.EntityFrameworkCore;

namespace PMGM.Api.Modules.Bootstrap;

public static class BootstrapEndpoints
{
    public static IEndpointRouteBuilder MapBootstrapEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapPost("/api/platform/bootstrap/plan", PlanAsync)
            .WithTags("Bootstrap institucional")
            .RequireAuthorization();

        endpoints.MapPost("/api/platform/bootstrap/apply", ApplyAsync)
            .WithTags("Bootstrap institucional")
            .RequireAuthorization();

        endpoints.MapGet("/api/platform/bootstrap/catalog", GetCatalogAsync)
            .WithTags("Bootstrap institucional")
            .RequireAuthorization();
        endpoints.MapPost("/api/platform/bootstrap/catalog/offices", CreateOfficeAsync)
            .WithTags("Catálogo institucional de cargos").RequireAuthorization();
        endpoints.MapPatch("/api/platform/bootstrap/catalog/offices/{code}", UpdateOfficeAsync)
            .WithTags("Catálogo institucional de cargos").RequireAuthorization();

        return endpoints;
    }

    private static bool CanManage(IInstitutionalAccessService access, HttpContext ctx)
        => access.IsPlatformSuperAdmin(ctx.User) || (access.HasOrderScope(ctx.User) && access.HasRole(ctx.User, InstitutionalRoles.GranLogiaAdmin));

    private static async Task<IResult> CreateOfficeAsync(HttpContext ctx, OfficeCatalogRequest request, BootstrapDbContext db, IInstitutionalAccessService access, CancellationToken ct)
    {
        if (!CanManage(access, ctx)) return Results.Forbid();
        var code = request.Code.Trim().ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(code) || code.Length > 120 || !System.Text.RegularExpressions.Regex.IsMatch(code, "^[a-z0-9][a-z0-9_-]{1,119}$"))
            return Results.BadRequest(new { code = "INVALID_CODE" });
        if (string.IsNullOrWhiteSpace(request.Name) || request.Name.Trim().Length > 240)
            return Results.BadRequest(new { code = "INVALID_NAME" });
        if (await db.OfficeDefinitions.AnyAsync(x => x.Code == code, ct)) return Results.Conflict(new { code = "DUPLICATE_CODE" });
        db.OfficeDefinitions.Add(new Entities.OfficeDefinition { Code = code, Name = request.Name.Trim(), Category = string.IsNullOrWhiteSpace(request.Category) ? BootstrapCodes.OfficeCategory.Administrative : request.Category.Trim(), OrganizationType = BootstrapCodes.WorkshopType, Description = request.Description?.Trim(), IsAdjunct = request.IsAdjunct ?? false, IsPrimary = request.IsPrimary ?? false, IsActive = true, SortOrder = request.SortOrder ?? 0 });
        await db.SaveChangesAsync(ct);
        return Results.Ok(new { code });
    }

    private static async Task<IResult> UpdateOfficeAsync(HttpContext ctx, string code, OfficeCatalogRequest request, BootstrapDbContext db, IInstitutionalAccessService access, CancellationToken ct)
    {
        if (!CanManage(access, ctx)) return Results.Forbid();
        var office = await db.OfficeDefinitions.SingleOrDefaultAsync(x => x.Code == code.Trim().ToLowerInvariant(), ct);
        if (office is null) return Results.NotFound();
        if (!string.IsNullOrWhiteSpace(request.Name)) office.Name = request.Name.Trim();
        if (request.Description is not null) office.Description = request.Description.Trim();
        if (request.Category is not null) office.Category = request.Category.Trim();
        if (request.IsAdjunct is not null) office.IsAdjunct = request.IsAdjunct.Value;
        if (request.IsPrimary is not null) office.IsPrimary = request.IsPrimary.Value;
        if (request.IsActive is not null) office.IsActive = request.IsActive.Value;
        if (request.SortOrder is not null) office.SortOrder = request.SortOrder.Value;
        await db.SaveChangesAsync(ct);
        return Results.Ok(new { code = office.Code });
    }

    private static async Task<IResult> PlanAsync(
        HttpContext httpContext,
        InstitutionalBootstrapRequest request,
        IInstitutionalAccessService access,
        IInstitutionalBootstrapService bootstrap,
        CancellationToken cancellationToken)
    {
        if (!access.IsPlatformSuperAdmin(httpContext.User))
            return Results.Forbid();

        var result = await bootstrap.PlanAsync(request, cancellationToken);
        httpContext.Response.Headers.CacheControl = "private, no-store";
        return result.Valid ? Results.Ok(result) : Results.BadRequest(result);
    }

    private static async Task<IResult> ApplyAsync(
        HttpContext httpContext,
        InstitutionalBootstrapRequest request,
        IInstitutionalAccessService access,
        IInstitutionalBootstrapService bootstrap,
        CancellationToken cancellationToken)
    {
        if (!access.IsPlatformSuperAdmin(httpContext.User))
            return Results.Forbid();

        var result = await bootstrap.ApplyAsync(httpContext, request, cancellationToken);
        httpContext.Response.Headers.CacheControl = "private, no-store";
        return result.Applied || result.AlreadyApplied ? Results.Ok(result) : Results.BadRequest(result);
    }

    private static async Task<IResult> GetCatalogAsync(
        HttpContext httpContext,
        IInstitutionalAccessService access,
        IInstitutionalBootstrapService bootstrap,
        CancellationToken cancellationToken)
    {
        if (!access.IsPlatformSuperAdmin(httpContext.User) &&
            (!access.HasOrderScope(httpContext.User) || !access.HasRole(httpContext.User, InstitutionalRoles.GranLogiaAdmin)))
        {
            return Results.Forbid();
        }

        var result = await bootstrap.GetCatalogAsync(cancellationToken);
        httpContext.Response.Headers.CacheControl = "private, no-store";
        return Results.Ok(result);
    }
}

public sealed record OfficeCatalogRequest(string Code, string? Name = null, string? Category = null, string? Description = null, bool? IsAdjunct = null, bool? IsPrimary = null, bool? IsActive = null, int? SortOrder = null);
