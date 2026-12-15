using System.Security.Claims;
using System.Text.RegularExpressions;
using System.Text;
using Microsoft.EntityFrameworkCore;
using PMGM.Api.Modules.Audit;
using PMGM.Api.Modules.Authorization;
using PMGM.Api.Modules.Bootstrap.Entities;

namespace PMGM.Api.Modules.Bootstrap;

/// <summary>Cuerpo del alta (POST) y de la edición (PATCH) de un cargo institucional.</summary>
public sealed record OfficeCatalogRequest(
    string? Code = null,
    string? Name = null,
    string? Category = null,
    string? Description = null,
    bool? IsAdjunct = null,
    bool? IsPrimary = null,
    bool? IsActive = null,
    int? SortOrder = null);

/// <summary>
/// Reglas puras del catálogo de cargos (sin base de datos): código, nombre, categoría y
/// protección de los cargos base sembrados. Devuelve códigos estables, nunca texto interno.
/// </summary>
public static class OfficeCatalogPolicy
{
    public const int MaxNameLength = 240;
    public const int MaxDescriptionLength = 1200;
    public const int MaxSortOrder = 9999;

    // El código viaja en la planilla CargosVigentes, cuyo límite es 32 caracteres [A-Za-z0-9_-].
    private static readonly Regex CodePattern = new(@"\A[a-z0-9][a-z0-9_-]{1,31}\z", RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private static readonly HashSet<string> Categories = new(StringComparer.Ordinal)
    {
        BootstrapCodes.OfficeCategory.Administrative,
        BootstrapCodes.OfficeCategory.Ritual
    };

    public static string? NormalizeCode(string? code)
    {
        var value = code?.Trim().ToLowerInvariant();
        return value is not null && CodePattern.IsMatch(value) ? OfficeCodeCatalog.Canonicalize(value) : null;
    }

    /// <summary>Los cargos base (sembrados como principales) no se desactivan ni cambian de naturaleza.</summary>
    public static bool IsProtectedBase(string code)
    {
        var canonical = OfficeCodeCatalog.Canonicalize(code);
        return BootstrapCodes.AllOffices.Any(x => x.IsPrimary && string.Equals(x.Code, canonical, StringComparison.Ordinal));
    }

    /// <summary>Valida los campos presentes. Null = válido; si no, el código estable del primer problema.</summary>
    public static string? ValidateFields(OfficeCatalogRequest request, bool creating)
    {
        if (creating && string.IsNullOrWhiteSpace(request.Name)) return "INVALID_NAME";
        if (request.Name is not null && (request.Name.Trim().Length is 0 or > MaxNameLength)) return "INVALID_NAME";
        if (request.Description is not null && request.Description.Trim().Length > MaxDescriptionLength) return "INVALID_DESCRIPTION";
        if (request.Category is not null && !Categories.Contains(request.Category.Trim())) return "INVALID_CATEGORY";
        if (request.SortOrder is < 0 or > MaxSortOrder) return "INVALID_SORT_ORDER";
        return null;
    }
}

/// <summary>Lectura de los códigos de cargo vigentes para validar la planilla CargosVigentes.</summary>
public static class OfficeCatalogReader
{
    /// <summary>
    /// Códigos activos del catálogo en la base de datos. Null (= usar el catálogo sembrado) solo si la
    /// tabla está vacía, es decir, si el bootstrap todavía no sembró los cargos.
    /// </summary>
    public static async Task<IReadOnlySet<string>?> ActiveCodesAsync(BootstrapDbContext db, CancellationToken ct)
    {
        var rows = await db.OfficeDefinitions.AsNoTracking()
            .Where(x => x.OrganizationType == BootstrapCodes.WorkshopType)
            .Select(x => new { x.Code, x.IsActive }).ToListAsync(ct);
        if (rows.Count == 0) return null;
        var active = rows.Where(x => x.IsActive).Select(x => x.Code).ToHashSet(StringComparer.Ordinal);
        foreach (var code in active.ToArray())
            foreach (var accepted in OfficeCodeCatalog.AcceptedCodes(code)) active.Add(accepted);
        return active;
    }
}

public static class OfficeCatalogEndpoints
{
    public static IEndpointRouteBuilder MapOfficeCatalogEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapPost("/api/platform/bootstrap/catalog/offices", CreateAsync)
            .WithTags("Catálogo institucional de cargos").RequireAuthorization();
        endpoints.MapPatch("/api/platform/bootstrap/catalog/offices/{code}", UpdateAsync)
            .WithTags("Catálogo institucional de cargos").RequireAuthorization();
        endpoints.MapGet("/api/platform/bootstrap/catalog/offices.csv", ExportCsvAsync)
            .WithTags("Catálogo institucional de cargos").RequireAuthorization();
        return endpoints;
    }

    /// <summary>Lectura del catálogo: Máster o administrador de Gran Logia con alcance de Orden.</summary>
    public static bool CanRead(IInstitutionalAccessService access, ClaimsPrincipal user)
        => access.IsPlatformSuperAdmin(user) ||
           (access.HasOrderScope(user) && access.HasRole(user, InstitutionalRoles.GranLogiaAdmin));

    /// <summary>Escritura: igual que la lectura, y «Ver como» nunca modifica el catálogo.</summary>
    public static bool CanManage(IInstitutionalAccessService access, ClaimsPrincipal user)
        => !user.HasClaim(c => c.Type == "pmgm_support_operator") && CanRead(access, user);

    private static IResult Reject(string code, int status = StatusCodes.Status400BadRequest)
        => Results.Json(new { code }, statusCode: status);

    private static async Task<IResult> CreateAsync(
        HttpContext ctx, OfficeCatalogRequest? request, BootstrapDbContext db,
        IInstitutionalAccessService access, CancellationToken ct)
    {
        if (!CanManage(access, ctx.User)) return Results.Forbid();
        if (request is null) return Reject("INVALID_REQUEST");
        var code = OfficeCatalogPolicy.NormalizeCode(request.Code);
        if (code is null) return Reject("INVALID_CODE");
        var invalid = OfficeCatalogPolicy.ValidateFields(request, creating: true);
        if (invalid is not null) return Reject(invalid);
        // Un cargo nuevo nunca es «principal» (solo los sembrados): evita crear cargos con peso propio.
        if (request.IsPrimary == true) return Reject("PRIMARY_NOT_EDITABLE");
        if (await db.OfficeDefinitions.AnyAsync(x => x.Code == code, ct))
            return Reject("DUPLICATE_CODE", StatusCodes.Status409Conflict);

        var office = new OfficeDefinition
        {
            Code = code,
            Name = request.Name!.Trim(),
            Category = request.Category?.Trim() ?? BootstrapCodes.OfficeCategory.Administrative,
            OrganizationType = BootstrapCodes.WorkshopType,
            Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim(),
            IsAdjunct = request.IsAdjunct ?? false,
            IsPrimary = false,
            IsActive = true,
            SortOrder = request.SortOrder ?? 0
        };
        db.OfficeDefinitions.Add(office);
        db.AuditEvents.Add(AuditEventFactory.Create(ctx, "system.offices.created", "OfficeDefinition", code, null,
            AuditResults.Success, new { code, name = office.Name, category = office.Category, isAdjunct = office.IsAdjunct }));
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException)
        {
            // Carrera con otro alta del mismo código: el índice único lo detiene.
            db.ChangeTracker.Clear();
            return Reject("DUPLICATE_CODE", StatusCodes.Status409Conflict);
        }
        return Results.Ok(new { code });
    }

    private static async Task<IResult> UpdateAsync(
        HttpContext ctx, string code, OfficeCatalogRequest? request, BootstrapDbContext db,
        IInstitutionalAccessService access, CancellationToken ct)
    {
        if (!CanManage(access, ctx.User)) return Results.Forbid();
        if (request is null) return Reject("INVALID_REQUEST");
        var normalized = OfficeCatalogPolicy.NormalizeCode(code);
        if (normalized is null) return Reject("INVALID_CODE");
        var invalid = OfficeCatalogPolicy.ValidateFields(request, creating: false);
        if (invalid is not null) return Reject(invalid);

        var office = await db.OfficeDefinitions.SingleOrDefaultAsync(x => x.Code == normalized, ct);
        if (office is null) return Results.NotFound();

        if (OfficeCatalogPolicy.IsProtectedBase(office.Code))
        {
            // Cargos base: se puede cambiar nombre visible, descripción y orden; nunca desactivarlos
            // ni cambiar su naturaleza (los usan otros procesos).
            if (request.IsActive == false) return Reject("BASE_OFFICE_PROTECTED", StatusCodes.Status409Conflict);
            if ((request.IsPrimary is not null && request.IsPrimary != office.IsPrimary) ||
                (request.IsAdjunct is not null && request.IsAdjunct != office.IsAdjunct) ||
                (request.Category is not null && request.Category.Trim() != office.Category))
                return Reject("BASE_OFFICE_PROTECTED", StatusCodes.Status409Conflict);
        }
        else if (request.IsPrimary is not null && request.IsPrimary != office.IsPrimary)
        {
            return Reject("PRIMARY_NOT_EDITABLE");
        }

        var before = new { office.Name, office.Category, office.Description, office.IsAdjunct, office.IsActive, office.SortOrder };
        if (request.Name is not null) office.Name = request.Name.Trim();
        if (request.Description is not null) office.Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim();
        if (request.Category is not null) office.Category = request.Category.Trim();
        if (request.IsAdjunct is not null) office.IsAdjunct = request.IsAdjunct.Value;
        if (request.IsActive is not null) office.IsActive = request.IsActive.Value;
        if (request.SortOrder is not null) office.SortOrder = request.SortOrder.Value;

        var action = request.IsActive is not null && before.IsActive != office.IsActive
            ? (office.IsActive ? "system.offices.activated" : "system.offices.deactivated")
            : "system.offices.updated";
        db.AuditEvents.Add(AuditEventFactory.Create(ctx, action, "OfficeDefinition", office.Code, null, AuditResults.Success,
            new { code = office.Code, before, after = new { office.Name, office.Category, office.Description, office.IsAdjunct, office.IsActive, office.SortOrder } }));
        await db.SaveChangesAsync(ct);
        return Results.Ok(new { code = office.Code });
    }

    private static async Task<IResult> ExportCsvAsync(
        HttpContext ctx, BootstrapDbContext db, IInstitutionalAccessService access, CancellationToken ct)
    {
        if (!CanManage(access, ctx.User)) return Results.Forbid();
        var offices = await db.OfficeDefinitions.AsNoTracking()
            .Where(x => x.OrganizationType == BootstrapCodes.WorkshopType)
            .OrderBy(x => x.SortOrder).ThenBy(x => x.Code)
            .Select(x => new { x.Code, x.Name, x.Category, x.Description, x.IsAdjunct, x.IsPrimary, x.IsActive, x.SortOrder })
            .ToListAsync(ct);
        static string Csv(string? value) => "\"" + (value ?? string.Empty).Replace("\"", "\"\"", StringComparison.Ordinal) + "\"";
        var lines = new List<string> { "code,name,category,description,isAdjunct,isPrimary,isActive,sortOrder" };
        lines.AddRange(offices.Select(x => string.Join(',', Csv(x.Code), Csv(x.Name), Csv(x.Category), Csv(x.Description), x.IsAdjunct, x.IsPrimary, x.IsActive, x.SortOrder)));
        return Results.File(Encoding.UTF8.GetBytes(string.Join("\r\n", lines) + "\r\n"), "text/csv", "catalogo-cargos.csv");
    }
}
