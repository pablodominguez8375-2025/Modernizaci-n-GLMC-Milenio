using Microsoft.EntityFrameworkCore;
using PMGM.Api.Data;
using PMGM.Api.Modules.Audit;
using PMGM.Api.Modules.Authorization;
using PMGM.Api.Modules.Ceremonies;
using PMGM.Api.Modules.Ceremonies.Entities;
using PMGM.Api.Modules.Privacy;

namespace PMGM.Api.Modules.SystemConfiguration;

public static class SystemConfigurationEndpoints
{
    private static readonly IReadOnlyDictionary<string, Definition> Definitions = new Dictionary<string, Definition>(StringComparer.OrdinalIgnoreCase)
    {
        ["system.workflow.initiation.approval_steps"] = new("Flujos", "Aprobaciones de iniciación", "text", "Régimen Interior|Gran Tesorería|Gran Hospitalaria|Gran Secretaría|Gran Maestría"),
        ["system.publication.candidate.minimum_days"] = new("Publicaciones", "Días mínimos de publicación", "integer", "20"),
        [CandidatePublicationEvidenceStore.FieldsCode] = new("Publicaciones", "Campos de publicación aprobados", "list", CandidatePublicationEvidenceStore.DefaultFields),
        ["system.interviews.minimum_count"] = new("Procesos", "Entrevistas mínimas", "integer", "3"),
        ["system.rejection.block_months"] = new("Procesos", "Meses de bloqueo tras rechazo", "integer", "12"),
        ["system.library.document_types"] = new("Biblioteca", "Tipos de publicación", "list", "Plancha|Libro|Revista|Ritual|Historia|Circular"),
        ["system.library.catalog_fields"] = new("Biblioteca", "Campos de catalogación", "list", "Autor|Título|Grado|Tema|Fecha|Palabras clave"),
        ["system.archive.document_series"] = new("Gran Archivo", "Series documentales", "list", "Decretos|Actas Gran Asamblea|Correspondencia|Patrimonio histórico"),
        ["system.archive.retention_policy"] = new("Gran Archivo", "Política de conservación", "text", "Según tabla de retención institucional vigente"),
        ["system.documents.allowed_extensions"] = new("Gestor documental", "Extensiones permitidas", "list", "pdf|docx|xlsx|jpg|png"),
        ["system.documents.maximum_size_mb"] = new("Gestor documental", "Tamaño máximo por archivo (MB)", "integer", "50"),
        ["system.treasury.cutoff_day"] = new("Tesorería", "Día de corte mensual", "integer", "5"),
        ["system.hospitalaria.replacement_days"] = new("Hospitalaria", "Plazo de reposición (días)", "integer", "30"),
        ["system.notifications.reminder_days"] = new("Notificaciones", "Anticipación de recordatorios (días)", "integer", "3"),
        ["system.security.session_minutes"] = new("Seguridad", "Duración de sesión (minutos)", "integer", "30"),
        ["system.permissions.system_administrators"] = new("Perfiles y permisos", "Administradores habilitados", "list", "Superadministrador|Administrador Gran Logia"),
        ["system.permissions.lodge_venerable"] = new("Perfiles y permisos", "Venerable Maestro", "list", "Supervisión general del Taller|Presidir Tenidas y Consejo de Administración|Revisar Tesorería|Revisar Hospitalaria|Firmar actas y documentos aplicables|Aprobar egresos según flujo|Ceremonias"),
        ["system.permissions.lodge_secretariat"] = new("Perfiles y permisos", "Secretaría del Taller", "list", "Ficha administrativa|Tenidas y asistencia|Actas y correspondencia|Insinuados|Solicitudes de ceremonias|Documentos y agenda"),
        ["system.permissions.lodge_treasury"] = new("Perfiles y permisos", "Tesorería del Taller", "list", "Cuotas|Ingresos|Egresos|Morosidad|Estados y rendiciones|Comprobantes"),
        ["system.permissions.lodge_hospitalaria"] = new("Perfiles y permisos", "Hospitalaria del Taller", "list", "Bolso de Hospitalaria|Ayudas y socorros|Reposiciones|Visitas|Estados y rendiciones"),
        ["system.permissions.lodge_orator"] = new("Perfiles y permisos", "Orador del Taller", "list", "Revisión normativa|Actas y extractos|Elecciones, votaciones y escrutinio|Memoria Anual|Retiros y documentos aplicables"),
        ["system.permissions.lodge_master_of_ceremonies"] = new("Perfiles y permisos", "Maestro de Ceremonias del Taller", "list", "Inventario del Taller (altas, bajas y estado de los bienes)"),
        ["system.permissions.lodge_first_warden"] = new("Perfiles y permisos", "Primer Vigilante", "list", "Docencia de Compañeros|Cámaras de instrucción|Asistencia|Trabajos|Seguimiento formativo"),
        ["system.permissions.lodge_second_warden"] = new("Perfiles y permisos", "Segundo Vigilante", "list", "Docencia de Aprendices|Cámaras de instrucción|Asistencia|Trabajos|Seguimiento formativo"),
        ["system.permissions.lodge_past_master"] = new("Perfiles y permisos", "Inmediato Ex-Venerable Maestro", "list", "Docencia de Maestros|Cámaras de instrucción|Asistencia|Trabajos|Seguimiento formativo|Consejo de Administración|Subrogación cuando corresponda"),
        ["system.permissions.grand_dignitaries"] = new("Perfiles y permisos", "Grandes dignatarios", "list", "Régimen Interior|Gran Tesorería|Gran Hospitalaria|Gran Secretaría|Gran Archivo|Gran Maestría"),
        ["system.backup.schedule"] = new("Respaldo y restauración", "Programación de respaldo", "text", "Diario 02:00 America/Santiago"),
        ["system.backup.retention_days"] = new("Respaldo y restauración", "Retención de respaldos (días)", "integer", "30"),
        ["system.backup.offsite_required"] = new("Respaldo y restauración", "Copia externa obligatoria", "text", "Sí"),
        ["system.mail.smtp_host"] = new("Correo electrónico", "Servidor SMTP", "text", "smtp.ejemplo.cl"),
        ["system.mail.smtp_port"] = new("Correo electrónico", "Puerto SMTP", "integer", "587"),
        ["system.mail.sender_address"] = new("Correo electrónico", "Cuenta remitente", "text", "notificaciones@ejemplo.cl"),
        [PrivacyContactPolicy.Code] = new("Privacidad", "Correo de contacto para derechos del titular (Ley 21.719)", "text", PrivacyContactPolicy.DefaultEmail),
        ["system.mail.sender_name"] = new("Correo electrónico", "Nombre del remitente", "text", "Gran Logia Mixta de Chile"),
        ["system.mail.security"] = new("Correo electrónico", "Seguridad de transporte", "list", "STARTTLS"),
        ["system.brand.organization_name"] = new("Identidad visual", "Nombre institucional", "text", "Gran Logia Mixta de Chile"),
        ["system.brand.primary_color"] = new("Identidad visual", "Color institucional principal", "text", "#06148E"),
        ["system.brand.secondary_color"] = new("Identidad visual", "Azul institucional complementario", "text", "#004AD4"),
        ["system.brand.gold_color"] = new("Identidad visual", "Dorado institucional", "text", "#F3C609"),
        ["system.brand.accent_color"] = new("Identidad visual", "Dorado institucional fuerte", "text", "#FBAE17"),
        ["system.brand.logo_reference"] = new("Identidad visual", "Referencia del logotipo", "text", "logo-institucional.svg"),
        ["system.identity.provider"] = new("Usuarios", "Proveedor de identidad", "text", "Keycloak"),
        ["system.identity.require_mfa_admins"] = new("Usuarios", "MFA obligatorio para administradores", "text", "Sí"),
        ["system.access.profile_definitions"] = new("Usuarios", "Definiciones independientes de perfiles", "text", "[]"),
        ["system.access.user_assignments"] = new("Usuarios", "Asignaciones de perfiles a usuarios", "text", "[]"),
        ["system.access.review_frequency_days"] = new("Auditoría de accesos", "Frecuencia de certificación (días)", "integer", "90")
    };

    public static IEndpointRouteBuilder MapSystemConfigurationEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/system/settings").WithTags("Sistema — Parametrización").RequireAuthorization();
        group.MapGet("/", GetAsync);
        group.MapGet("/{code}/versions", GetVersionsAsync);
        group.MapPost("/{code}", CreateVersionAsync);
        return endpoints;
    }

    private static async Task<IResult> GetAsync(HttpContext context, PmgmDbContext db, IInstitutionalAccessService access, CancellationToken cancellationToken)
    {
        if (!access.CanConfigureSystem(context.User)) return Results.Forbid();
        var chileToday = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeBySystemTimeZoneId(DateTimeOffset.UtcNow, "America/Santiago").DateTime);
        var stored = await db.InstitutionalRuleSettings.AsNoTracking()
            .Where(x => x.Code.StartsWith("system.") &&
                x.EffectiveFrom <= chileToday &&
                (x.EffectiveTo == null || x.EffectiveTo >= chileToday) &&
                (x.Status == "active" ||
                    (x.Code == PrivacyContactPolicy.Code &&
                     (x.Status == "scheduled" || x.Status == "retired"))))
            .OrderByDescending(x => x.EffectiveFrom).ToListAsync(cancellationToken);
        CandidatePublicationFieldPolicy publicationPolicy;
        try { publicationPolicy = await CandidatePublicationEvidenceStore.ResolvePolicyAsync(db, chileToday, cancellationToken); }
        catch (InvalidOperationException exception) { return Results.Conflict(new { message = exception.Message }); }
        var items = Definitions.Select(pair =>
        {
            if (pair.Key == CandidatePublicationEvidenceStore.FieldsCode)
                return new SystemSettingResponse(pair.Key, pair.Value.Category, pair.Value.Label, pair.Value.ValueType,
                    string.Join('|', publicationPolicy.VisibleFields), publicationPolicy.EffectiveFrom ?? new DateOnly(2026, 1, 1),
                    publicationPolicy.SourceReference, publicationPolicy.VersionId is null ? "default" : "active");
            var active = stored.FirstOrDefault(x => x.Code == pair.Key);
            return new SystemSettingResponse(pair.Key, pair.Value.Category, pair.Value.Label, pair.Value.ValueType,
                active?.Value ?? pair.Value.DefaultValue, active?.EffectiveFrom ?? new DateOnly(2026, 1, 1),
                active?.SourceReference ?? "Configuración base Proyecto Centenario", active is null ? "default" : "active");
        });
        return Results.Ok(new { total = Definitions.Count, items });
    }

    private static async Task<IResult> GetVersionsAsync(string code, HttpContext context, PmgmDbContext db, IInstitutionalAccessService access, CancellationToken cancellationToken)
    {
        if (!access.CanConfigureSystem(context.User)) return Results.Forbid();
        if (!Definitions.ContainsKey(code)) return Results.BadRequest(new { message = "El parámetro no pertenece al catálogo administrable." });
        var versions = await db.InstitutionalRuleSettings.AsNoTracking().Where(x => x.Code == code)
            .OrderByDescending(x => x.EffectiveFrom).ThenByDescending(x => x.CreatedAtUtc)
            .Select(x => new SystemSettingVersionResponse(x.Id, x.Value, x.EffectiveFrom, x.EffectiveTo, x.SourceReference ?? "Sin referencia", x.Status, x.CreatedAtUtc))
            .ToListAsync(cancellationToken);
        return Results.Ok(new { total = versions.Count, items = versions });
    }

    private static async Task<IResult> CreateVersionAsync(string code, CreateSystemSettingVersionRequest request, HttpContext context, PmgmDbContext db, IInstitutionalAccessService access, IAuditService audit, CancellationToken cancellationToken)
    {
        if (!access.CanConfigureSystem(context.User)) return Results.Forbid();
        if (!Definitions.TryGetValue(code, out var definition)) return Results.BadRequest(new { message = "El parámetro no pertenece al catálogo administrable." });
        var value = request.Value.Trim();
        if (string.IsNullOrWhiteSpace(value) || string.IsNullOrWhiteSpace(request.SourceReference)) return Results.BadRequest(new { message = "Valor y fundamento son obligatorios." });
        if (definition.ValueType == "integer" && (!int.TryParse(value, out var number) || number < 0 || number > 3650)) return Results.BadRequest(new { message = "El valor numérico configurado no es válido." });
        if (string.Equals(code, PrivacyContactPolicy.Code, StringComparison.OrdinalIgnoreCase))
        {
            var email = PrivacyContactPolicy.Normalize(value);
            if (email is null) return Results.BadRequest(new { message = "El contacto de privacidad debe ser un único correo electrónico válido de máximo 254 caracteres." });
            value = email;
            code = PrivacyContactPolicy.Code;
        }
        var isPublicationPolicy = string.Equals(code, CandidatePublicationEvidenceStore.FieldsCode, StringComparison.OrdinalIgnoreCase);
        var isPrivacyContact = string.Equals(code, PrivacyContactPolicy.Code, StringComparison.OrdinalIgnoreCase);
        if (isPublicationPolicy) code = CandidatePublicationEvidenceStore.FieldsCode;
        var chileToday = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeBySystemTimeZoneId(DateTimeOffset.UtcNow, "America/Santiago").DateTime);
        if (isPublicationPolicy)
        {
            var normalized = CandidatePublicationEvidenceStore.NormalizeFields(value);
            if (normalized is null) return Results.BadRequest(new { message = "La publicación requiere exclusivamente Fotografía, Nombre completo y Taller; no se pueden agregar datos privados ni quitar campos aprobados." });
            if (request.EffectiveFrom < chileToday) return Results.BadRequest(new { message = "La política debe aplicar hacia adelante; no se puede cambiar evidencia histórica." });
            if (await db.InstitutionalRuleSettings.AnyAsync(x => x.Code == code && x.EffectiveFrom >= request.EffectiveFrom, cancellationToken))
                return Results.Conflict(new { message = "La nueva vigencia debe ser posterior a las versiones ya registradas." });
            value = normalized;
        }
        if (isPrivacyContact)
        {
            if (request.EffectiveFrom < chileToday)
                return Results.BadRequest(new { message = "La vigencia del contacto de privacidad no puede comenzar en el pasado." });
            if (await db.InstitutionalRuleSettings.AnyAsync(x =>
                    x.Code == code && x.EffectiveFrom >= request.EffectiveFrom, cancellationToken))
                return Results.Conflict(new { message = "La nueva vigencia debe ser posterior a todas las versiones registradas." });
        }
        // Corregir un valor con la misma fecha de vigencia: la versión anterior de ese día queda «superseded»
        // (se conserva en el historial) y la nueva toma su lugar. Solo se permite si es la última versión del
        // parámetro; las políticas con reglas propias (publicación, contacto de privacidad) ya se resolvieron arriba.
        // Serializa las correcciones del mismo parámetro: dos solicitudes simultáneas no pueden dejar dos versiones vigentes.
        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(hashtext({"system.setting:" + code}))", cancellationToken);
        var sameDate = await db.InstitutionalRuleSettings
            .Where(x => x.Code == code && x.EffectiveFrom == request.EffectiveFrom && x.Status != "superseded")
            .ToListAsync(cancellationToken);
        var superseded = new List<InstitutionalRuleSetting>();
        if (sameDate.Count > 0)
        {
            if (!sameDate.All(x => x.Status is "active" or "scheduled"))
                return Results.Conflict(new { message = "Solo se pueden corregir versiones activas o programadas con esa fecha de vigencia." });
            if (await db.InstitutionalRuleSettings.AnyAsync(x => x.Code == code && x.EffectiveFrom > request.EffectiveFrom &&
                    x.Status != "superseded", cancellationToken))
                return Results.Conflict(new { message = "Ya existe una versión del parámetro con esa fecha de vigencia y ya no es la última; registre la corrección con una vigencia posterior." });
            foreach (var old in sameDate) { old.Status = "superseded"; superseded.Add(old); }
        }
        var supersededIds = superseded.Select(x => x.Id).ToList();
        var previous = await db.InstitutionalRuleSettings.Where(x => x.Code == code && !supersededIds.Contains(x.Id) &&
            ((isPublicationPolicy || isPrivacyContact)
                ? x.Status == "active" || x.Status == "scheduled" || x.Status == "retired"
                : x.Status == "active") &&
            (x.EffectiveTo == null || x.EffectiveTo >= request.EffectiveFrom)).OrderByDescending(x => x.EffectiveFrom).FirstOrDefaultAsync(cancellationToken);
        if (previous is not null) { previous.EffectiveTo = request.EffectiveFrom.AddDays(-1); previous.Status = "retired"; }
        var status = request.EffectiveFrom > ((isPublicationPolicy || isPrivacyContact) ? chileToday : DateOnly.FromDateTime(DateTime.UtcNow)) ? "scheduled" : "active";
        var entity = new InstitutionalRuleSetting { Code = code, Value = value, EffectiveFrom = request.EffectiveFrom, Status = status, SourceReference = request.SourceReference.Trim() };
        db.InstitutionalRuleSettings.Add(entity);
        foreach (var old in superseded)
            audit.Add(context, "system.setting.version_superseded", nameof(InstitutionalRuleSetting), old.Id.ToString(), null, AuditResults.Success,
                new { old.Code, previousValue = old.Value, newValue = value, old.EffectiveFrom, previousSourceReference = old.SourceReference, reason = request.SourceReference.Trim(), replacedById = entity.Id });
        audit.Add(context, "system.setting.version_created", nameof(InstitutionalRuleSetting), entity.Id.ToString(), null, AuditResults.Success, new { entity.Code, entity.Value, entity.EffectiveFrom, entity.SourceReference, previousId = previous?.Id });
        await db.SaveChangesAsync(cancellationToken);
        await tx.CommitAsync(cancellationToken);
        return Results.Created($"/api/system/settings/{Uri.EscapeDataString(code)}", new SystemSettingResponse(code, definition.Category, definition.Label, definition.ValueType, entity.Value, entity.EffectiveFrom, entity.SourceReference, entity.Status));
    }

    private sealed record Definition(string Category, string Label, string ValueType, string DefaultValue);
}

public sealed record CreateSystemSettingVersionRequest(string Value, DateOnly EffectiveFrom, string SourceReference);
public sealed record SystemSettingResponse(string Code, string Category, string Label, string ValueType, string Value, DateOnly EffectiveFrom, string SourceReference, string Status);
public sealed record SystemSettingVersionResponse(Guid Id, string Value, DateOnly EffectiveFrom, DateOnly? EffectiveTo, string SourceReference, string Status, DateTimeOffset CreatedAtUtc);
