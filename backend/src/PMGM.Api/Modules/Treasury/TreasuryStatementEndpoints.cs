using Microsoft.EntityFrameworkCore;
using PMGM.Api.Data;
using PMGM.Api.Modules.Audit;
using PMGM.Api.Modules.Authorization;
using PMGM.Api.Modules.Bootstrap;
using PMGM.Api.Modules.Membership;
using MemberMembership = PMGM.Api.Modules.Membership.Entities.Membership;
using PMGM.Api.Modules.Treasury.Entities;

namespace PMGM.Api.Modules.Treasury;

public static class TreasuryStatementEndpoints
{
    public static RouteGroupBuilder MapTreasuryStatementEndpoints(this RouteGroupBuilder group)
    {
        group.MapPost("/talleres/{organizationId:guid}/cuadros", CreateAsync);
        group.MapGet("/talleres/{organizationId:guid}/cuadros", ListAsync);
        group.MapPost("/cuadros/{statementId:guid}/lineas", AddLineAsync);
        group.MapPost("/cuadros/{statementId:guid}/generar-lineas", GenerateLinesAsync);
        group.MapPost("/cuadros/{statementId:guid}/pagos", AddPaymentAsync);
        group.MapPost("/cuadros/{statementId:guid}/enviar", SubmitAsync);
        group.MapPost("/cuadros/{statementId:guid}/conciliar", ReconcileAsync);
        group.MapGet("/cuadros/{statementId:guid}", GetAsync);
        return group;
    }

    private static async Task<IResult> GenerateLinesAsync(Guid statementId, GenerateTreasuryStatementLinesRequest request,
        HttpContext context, PmgmDbContext db, IInstitutionalAccessService access, IAuditService audit,
        ITreasuryOrdinaryDuesEligibilityService duesEligibility, CancellationToken cancellationToken)
    {
        if (request.ApprenticeAmount < 0 || request.FellowcraftAmount < 0 || request.MasterAmount < 0)
            return Results.BadRequest(new { message = "Las cuotas base no pueden ser negativas." });

        var statement = await db.TreasuryMonthlyStatements.Include(x => x.Lines)
            .SingleOrDefaultAsync(x => x.Id == statementId, cancellationToken);
        if (statement is null) return Results.NotFound();
        if (!access.CanPrepareTreasuryStatement(context.User, statement.OrganizationId)) return Results.Forbid();
        if (!await DynamicTreasuryAccess.AllowsAsync(db, context.User, statement.OrganizationId, "create", cancellationToken)) return Results.Forbid();
        if (statement.Status != TreasuryCodes.StatementStatus.Draft || statement.Lines.Count != 0)
            return Results.Conflict(new { message = "La generación automática requiere un cuadro vacío en borrador." });

        var territory = await WorkshopOriente.TerritoryAsync(db, statement.OrganizationId, cancellationToken);
        if (territory is null) return Results.Conflict(new { message = "Complete el Oriente y país en la Ficha del Taller antes de generar el Cuadro." });

        var cutoff = statement.CutoffDate;
        var monthlyCharges = await db.LodgeMemberCharges.AsNoTracking()
            .Include(x => x.FeePlan)
            .Where(x => x.OrganizationId == statement.OrganizationId &&
                        x.PeriodYear == statement.PeriodYear && x.PeriodMonth == statement.PeriodMonth && x.Currency == statement.Currency)
            .ToListAsync(cancellationToken);
        var memberships = await db.Memberships.AsNoTracking()
            .Where(x => x.OrganizationId == statement.OrganizationId && x.StartDate <= cutoff &&
                        x.Status == MembershipCodes.MembershipStatus.Active &&
                        (x.EndDate == null || x.EndDate >= cutoff))
            .OrderBy(x => x.StartDate)
            .ToListAsync(cancellationToken);
        if (memberships.Count == 0)
            return Results.Conflict(new { message = "El Taller no tiene miembros vigentes a la fecha de corte." });

        var pastActiveChargeIds = monthlyCharges
            .Where(x => x.FeePlan.FeeType == TreasuryCodes.LodgeFeeType.PastActive)
            .Select(x => x.MemberId)
            .ToHashSet();
        var billableMemberships = new List<MemberMembership>();
        foreach (var membership in memberships)
        {
            // Legacy data may still carry Past Activo as membership/fee type. New data uses the institutional state.
            if (membership.MembershipType == GrandTreasuryFeeSchedule.PastActiveMembershipType ||
                pastActiveChargeIds.Contains(membership.MemberId))
            {
                continue;
            }

            var eligibility = await duesEligibility.GetAsync(
                statement.OrganizationId,
                membership.MemberId,
                cutoff,
                cancellationToken);
            if (eligibility?.GeneratesOrdinaryDues == true)
            {
                billableMemberships.Add(membership);
            }
        }
        if (billableMemberships.Count == 0)
            return Results.Conflict(new { message = "No hay miembros facturables a Gran Tesorería en el Cuadro." });

        var memberIds = billableMemberships.Select(x => x.MemberId).Distinct().ToArray();
        var degreeEvents = await db.DegreeEvents.AsNoTracking()
            .Where(x => x.OrganizationId == statement.OrganizationId && memberIds.Contains(x.MemberId) && x.EffectiveDate <= cutoff)
            .OrderByDescending(x => x.EffectiveDate).ThenByDescending(x => x.RecordedAtUtc)
            .ToListAsync(cancellationToken);
        var offices = await db.OfficeAssignments.AsNoTracking()
            .Where(x => x.OrganizationId == statement.OrganizationId && memberIds.Contains(x.MemberId) &&
                        x.StartDate <= cutoff && (x.EndDate == null || x.EndDate >= cutoff))
            .OrderByDescending(x => x.StartDate).ThenByDescending(x => x.CreatedAtUtc)
            .ToListAsync(cancellationToken);
        var adjustments = await db.TreasuryAdjustments.AsNoTracking()
            .Where(x => memberIds.Contains(x.MemberId) && x.Status == TreasuryCodes.AdjustmentStatus.Active &&
                        (x.OrganizationId == null || x.OrganizationId == statement.OrganizationId) &&
                        x.EffectiveFrom <= cutoff && (x.EffectiveUntil == null || x.EffectiveUntil >= cutoff))
            .OrderByDescending(x => x.EffectiveFrom)
            .ToListAsync(cancellationToken);

        var loadedDegrees = await PMGM.Api.Modules.Membership.LoadedDegreeFallback.LoadAsync(db, memberIds, cancellationToken);
        var missingDegreeMembers = billableMemberships
            .Where(x => degreeEvents.All(d => d.MemberId != x.MemberId) && !loadedDegrees.ContainsKey(x.MemberId))
            .Select(x => x.MemberId).Distinct().ToArray();
        var multipleAdjustmentMembers = adjustments.GroupBy(x => x.MemberId)
            .Where(x => x.Count() > 1).Select(x => x.Key).ToArray();
        if (missingDegreeMembers.Length != 0 || multipleAdjustmentMembers.Length != 0)
            return Results.Conflict(new
            {
                message = "No fue posible generar líneas por antecedentes incompletos o incompatibles.",
                missingDegreeMembers,
                multipleAdjustmentMembers
            });

        foreach (var membership in billableMemberships)
        {
            var charge = monthlyCharges.FirstOrDefault(x => x.MemberId == membership.MemberId);
            var degree = degreeEvents.FirstOrDefault(x => x.MemberId == membership.MemberId)?.Degree ?? loadedDegrees[membership.MemberId];
            var contributionType = charge?.FeePlan.FeeType ?? TreasuryCodes.LodgeFeeType.Normal;
            var official = charge is null ? await GrandTreasuryTariff.ResolveAsync(db, contributionType, territory, cutoff, cancellationToken) : null;
            if (charge is null && (official is null || official.Value.Currency != statement.Currency))
                return Results.Conflict(new { message = "No hay tarifa oficial para esta categoría, zona, moneda y período.", memberId = membership.MemberId, contributionType });
            // Existing charges retain their financial snapshot, irrespective of later decrees or Ficha changes.
            decimal? baseAmount = charge?.GrandTreasuryAmount ?? official?.Amount;
            if (baseAmount is null) return Results.Conflict(new { message = "No existe una cuota oficial aplicable para esta línea." });
            var memberOffices = offices.Where(x => x.MemberId == membership.MemberId)
                .Select(x => OfficeCodeCatalog.Canonicalize(x.OfficeType))
                .Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            var adjustment = adjustments.FirstOrDefault(x => x.MemberId == membership.MemberId);
            var adjustmentAmount = adjustment?.Amount ?? 0m;
            if ((RequiresAuthorizationReference(contributionType) || adjustmentAmount != 0m) && string.IsNullOrWhiteSpace(adjustment?.AuthorizationReference))
                return Results.Conflict(new { message = "Toda cuota distinta de la normal requiere el respaldo de una plancha de autorización antes de generar el Cuadro.", memberId = membership.MemberId });
            if (baseAmount.Value + adjustmentAmount < 0)
                return Results.Conflict(new { message = "Un ajuste deja una cuota individual negativa.", memberId = membership.MemberId });

            var line = new TreasuryMonthlyStatementLine
            {
                StatementId = statement.Id,
                MemberId = membership.MemberId,
                MembershipId = membership.Id,
                DegreeCodeAtCutoff = degree,
                OfficeCodeAtCutoff = memberOffices.Length == 0 ? null : string.Join("|", memberOffices),
                BaseAmount = baseAmount.Value,
                AdjustmentAmount = adjustmentAmount,
                AdjustmentType = contributionType,
                AuthorizationReference = adjustment?.AuthorizationReference,
                IdentityMatchStatus = TreasuryCodes.IdentityMatchStatus.Matched
            };
            db.TreasuryMonthlyStatementLines.Add(line);
        }

        audit.Add(context, "treasury.statement.lines_generated", nameof(TreasuryMonthlyStatement), statement.Id.ToString(),
            statement.OrganizationId, AuditResults.Success, new { cutoff, lines = statement.Lines.Count });
        await db.SaveChangesAsync(cancellationToken);
        var memberDetails = await GetMemberDetailsAsync(db, statement.Lines, cancellationToken);
        return Results.Ok(ToResponse(statement, includeMemberDetail: true, memberDetails: memberDetails));
    }

    private static async Task<IResult> CreateAsync(Guid organizationId, CreateTreasuryStatementRequest request,
        HttpContext context, PmgmDbContext db, IInstitutionalAccessService access, IAuditService audit,
        CancellationToken cancellationToken)
    {
        if (!access.CanPrepareTreasuryStatement(context.User, organizationId)) return Results.Forbid();
        if (!await DynamicTreasuryAccess.AllowsAsync(db, context.User, organizationId, "create", cancellationToken)) return Results.Forbid();
        if (request.PeriodYear is < 2000 or > 2200 || request.PeriodMonth is < 1 or > 12)
            return Results.BadRequest(new { message = "El período indicado no es válido." });
        if (!await db.Organizations.AnyAsync(x => x.Id == organizationId, cancellationToken))
            return Results.NotFound(new { message = "El Taller no existe." });
        if (await db.TreasuryMonthlyStatements.AnyAsync(x => x.OrganizationId == organizationId &&
            x.PeriodYear == request.PeriodYear && x.PeriodMonth == request.PeriodMonth && x.RectifiesStatementId == null,
            cancellationToken))
            return Results.Conflict(new { message = "Ya existe un cuadro activo para el Taller y período." });

        var statement = new TreasuryMonthlyStatement
        {
            OrganizationId = organizationId,
            Currency = await TreasuryCurrency.ForOrganizationAsync(db, organizationId, cancellationToken),
            PeriodYear = request.PeriodYear,
            PeriodMonth = request.PeriodMonth,
            CutoffDate = request.CutoffDate,
            Status = TreasuryCodes.StatementStatus.Draft,
            SourceReference = request.SourceReference
        };
        db.TreasuryMonthlyStatements.Add(statement);
        audit.Add(context, "treasury.statement.created", nameof(TreasuryMonthlyStatement), statement.Id.ToString(),
            organizationId, AuditResults.Success, new { statement.PeriodYear, statement.PeriodMonth });
        await db.SaveChangesAsync(cancellationToken);
        return Results.Created($"/api/tesoreria/cuadros/{statement.Id}", ToResponse(statement));
    }

    private static async Task<IResult> ListAsync(
        Guid organizationId,
        int? year,
        int? month,
        HttpContext context,
        PmgmDbContext db,
        IInstitutionalAccessService access,
        CancellationToken cancellationToken)
    {
        if (!access.CanPrepareTreasuryStatement(context.User, organizationId) &&
            !access.CanReadLodgeTreasury(context.User, organizationId) &&
            !access.CanManageTreasuryRegularity(context.User))
            return Results.Forbid();
        if (access.CanManageTreasuryRegularity(context.User) && !await DynamicGrandTreasuryAccess.AllowsAsync(db, context.User, "view", cancellationToken)) return Results.Forbid();
        if (!access.CanManageTreasuryRegularity(context.User) && !await DynamicTreasuryAccess.AllowsAsync(db, context.User, organizationId, "view", cancellationToken)) return Results.Forbid();

        context.Response.Headers.CacheControl = "private, no-store";
        var query = db.TreasuryMonthlyStatements.AsNoTracking()
            .Where(x => x.OrganizationId == organizationId);
        if (year is not null) query = query.Where(x => x.PeriodYear == year.Value);
        if (month is not null) query = query.Where(x => x.PeriodMonth == month.Value);

        var rows = await query
            .OrderByDescending(x => x.PeriodYear)
            .ThenByDescending(x => x.PeriodMonth)
            .ThenByDescending(x => x.CreatedAtUtc)
            .Select(x => new
            {
                x.Id, x.OrganizationId, x.PeriodYear, x.PeriodMonth, x.CutoffDate, x.Status,
                x.SourceReference, x.SubmittedAtUtc, x.ReconciledAtUtc, x.ClosedAtUtc
            })
            .Take(24)
            .ToListAsync(cancellationToken);

        return Results.Ok(new { total = rows.Count, items = rows });
    }

    private static async Task<IResult> AddLineAsync(Guid statementId, AddTreasuryStatementLineRequest request,
        HttpContext context, PmgmDbContext db, IInstitutionalAccessService access, IAuditService audit,
        CancellationToken cancellationToken)
    {
        var statement = await db.TreasuryMonthlyStatements.FindAsync([statementId], cancellationToken);
        if (statement is null) return Results.NotFound();
        if (!access.CanPrepareTreasuryStatement(context.User, statement.OrganizationId)) return Results.Forbid();
        if (!await DynamicTreasuryAccess.AllowsAsync(db, context.User, statement.OrganizationId, "write", cancellationToken)) return Results.Forbid();
        if (statement.Status != TreasuryCodes.StatementStatus.Draft)
            return Results.Conflict(new { message = "Sólo se pueden modificar cuadros en borrador." });
        if (!TreasuryCodes.IdentityMatchStatus.IsValid(request.IdentityMatchStatus))
            return Results.BadRequest(new { message = "El estado de identidad no es válido." });
        if (request.IdentityMatchStatus == TreasuryCodes.IdentityMatchStatus.Matched && request.MemberId is null)
            return Results.BadRequest(new { message = "Una identidad conciliada debe estar vinculada a un hermano." });
        if (request.BaseAmount < 0 || request.BaseAmount + request.AdjustmentAmount < 0)
            return Results.BadRequest(new { message = "La cuota resultante no puede ser negativa." });
        if (request.AdjustmentAmount != 0 && string.IsNullOrWhiteSpace(request.AuthorizationReference))
            return Results.BadRequest(new { message = "Toda rebaja o ajuste requiere una referencia de autorización." });
        if (RequiresAuthorizationReference(request.AdjustmentType) && string.IsNullOrWhiteSpace(request.AuthorizationReference))
            return Results.BadRequest(new { message = "Toda cuota distinta de la normal requiere una plancha de autorización." });
        if (request.MemberId is not null && !await db.Members.AnyAsync(x => x.Id == request.MemberId, cancellationToken))
            return Results.NotFound(new { message = "El hermano no existe." });
        if (request.MembershipId is not null && !await db.Memberships.AnyAsync(x => x.Id == request.MembershipId &&
            x.OrganizationId == statement.OrganizationId && x.MemberId == request.MemberId, cancellationToken))
            return Results.BadRequest(new { message = "La pertenencia no corresponde al hermano y Taller del cuadro." });

        var line = new TreasuryMonthlyStatementLine
        {
            StatementId = statementId,
            MemberId = request.MemberId,
            MembershipId = request.MembershipId,
            DegreeCodeAtCutoff = request.DegreeCodeAtCutoff,
            OfficeCodeAtCutoff = request.OfficeCodeAtCutoff,
            BaseAmount = request.BaseAmount,
            AdjustmentAmount = request.AdjustmentAmount,
            AdjustmentType = request.AdjustmentType,
            AuthorizationReference = request.AuthorizationReference,
            Observation = request.Observation,
            IdentityMatchStatus = request.IdentityMatchStatus
        };
        db.TreasuryMonthlyStatementLines.Add(line);
        audit.Add(context, "treasury.statement.line_added", nameof(TreasuryMonthlyStatementLine), line.Id.ToString(),
            statement.OrganizationId, AuditResults.Success, new { statementId, line.DegreeCodeAtCutoff, line.BaseAmount, line.AdjustmentAmount });
        await db.SaveChangesAsync(cancellationToken);
        return Results.Created($"/api/tesoreria/cuadros/{statementId}", new { line.Id, line.PayableAmount });
    }

    private static async Task<IResult> AddPaymentAsync(Guid statementId, AddTreasuryPaymentRequest request,
        HttpContext context, PmgmDbContext db, IInstitutionalAccessService access, IAuditService audit,
        CancellationToken cancellationToken)
    {
        var statement = await db.TreasuryMonthlyStatements.FindAsync([statementId], cancellationToken);
        if (statement is null) return Results.NotFound();
        if (!access.CanPrepareTreasuryStatement(context.User, statement.OrganizationId)) return Results.Forbid();
        if (!await DynamicTreasuryAccess.AllowsAsync(db, context.User, statement.OrganizationId, "write", cancellationToken)) return Results.Forbid();
        if (statement.Status != TreasuryCodes.StatementStatus.Draft)
            return Results.Conflict(new { message = "Los pagos sólo pueden registrarse mientras el Cuadro está en borrador." });
        if (!TreasuryCodes.PaymentMethod.IsValid(request.PaymentMethod) || request.Amount <= 0)
            return Results.BadRequest(new { message = "El medio de pago o el monto no es válido." });
        if (string.IsNullOrWhiteSpace(request.PayerDisplayName) || string.IsNullOrWhiteSpace(request.Reference))
            return Results.BadRequest(new { message = "Pagador y referencia/comprobante son obligatorios para registrar el pago." });

        var payment = new TreasuryPayment
        {
            StatementId = statementId,
            PaymentMethod = request.PaymentMethod,
            PaymentDate = request.PaymentDate,
            Amount = request.Amount,
            PayerDisplayName = request.PayerDisplayName,
            PayerRut = request.PayerRut,
            Reference = request.Reference
        };
        db.TreasuryPayments.Add(payment);
        audit.Add(context, "treasury.statement.payment_added", nameof(TreasuryPayment), payment.Id.ToString(),
            statement.OrganizationId, AuditResults.Success, new { statementId, payment.PaymentMethod, payment.Amount });
        await db.SaveChangesAsync(cancellationToken);
        return Results.Created($"/api/tesoreria/cuadros/{statementId}", new { payment.Id });
    }

    private static async Task<IResult> SubmitAsync(Guid statementId, HttpContext context, PmgmDbContext db,
        IInstitutionalAccessService access, IAuditService audit, CancellationToken cancellationToken)
    {
        var statement = await db.TreasuryMonthlyStatements.Include(x => x.Lines).Include(x => x.Payments)
            .SingleOrDefaultAsync(x => x.Id == statementId, cancellationToken);
        if (statement is null) return Results.NotFound();
        if (!access.CanPrepareTreasuryStatement(context.User, statement.OrganizationId)) return Results.Forbid();
        if (!await DynamicTreasuryAccess.AllowsAsync(db, context.User, statement.OrganizationId, "write", cancellationToken)) return Results.Forbid();
        if (statement.Status != TreasuryCodes.StatementStatus.Draft || statement.Lines.Count == 0)
            return Results.Conflict(new { message = "El cuadro debe estar en borrador y contener líneas antes de enviarse." });
        var totals = TreasuryStatementTotals.Calculate(statement.Lines, statement.Payments);
        var unresolved = statement.Lines.Count(x => x.IdentityMatchStatus != TreasuryCodes.IdentityMatchStatus.Matched);
        var missingAuthorization = statement.Lines.Count(x => (RequiresAuthorizationReference(x.AdjustmentType) || x.AdjustmentAmount != 0m) && string.IsNullOrWhiteSpace(x.AuthorizationReference));
        if (totals.DifferenceAmount != 0 || unresolved != 0 || missingAuthorization != 0)
            return Results.Conflict(new { message = "El cuadro no puede enviarse mientras exista diferencia, identidad sin conciliar o cuota especial sin plancha.", totals, unresolvedIdentities = unresolved, missingAuthorization });
        statement.Status = TreasuryCodes.StatementStatus.Submitted;
        statement.SubmittedAtUtc = DateTimeOffset.UtcNow;
        audit.Add(context, "treasury.statement.submitted", nameof(TreasuryMonthlyStatement), statement.Id.ToString(),
            statement.OrganizationId, AuditResults.Success, new { lines = statement.Lines.Count });
        await db.SaveChangesAsync(cancellationToken);
        var memberDetails = await GetMemberDetailsAsync(db, statement.Lines, cancellationToken);
        return Results.Ok(ToResponse(statement, includeMemberDetail: true, memberDetails: memberDetails));
    }

    private static async Task<IResult> ReconcileAsync(Guid statementId, HttpContext context, PmgmDbContext db,
        IInstitutionalAccessService access, IAuditService audit, CancellationToken cancellationToken)
    {
        if (!access.CanManageTreasuryRegularity(context.User)) return Results.Forbid();
        if (!await DynamicGrandTreasuryAccess.AllowsAsync(db, context.User, "write", cancellationToken)) return Results.Forbid();
        var statement = await db.TreasuryMonthlyStatements.Include(x => x.Lines).Include(x => x.Payments)
            .SingleOrDefaultAsync(x => x.Id == statementId, cancellationToken);
        if (statement is null) return Results.NotFound();
        if (statement.Status is not (TreasuryCodes.StatementStatus.Submitted or TreasuryCodes.StatementStatus.Observed))
            return Results.Conflict(new { message = "El cuadro debe estar enviado u observado para conciliarse." });
        var totals = TreasuryStatementTotals.Calculate(statement.Lines, statement.Payments);
        var unresolved = statement.Lines.Count(x => x.IdentityMatchStatus != TreasuryCodes.IdentityMatchStatus.Matched);
        if (totals.DifferenceAmount != 0 || unresolved != 0)
            return Results.Conflict(new { message = "El cuadro mantiene diferencias u observaciones de identidad.", totals, unresolvedIdentities = unresolved });

        statement.Status = TreasuryCodes.StatementStatus.Reconciled;
        statement.ReconciledAtUtc = DateTimeOffset.UtcNow;
        statement.BankReceiptConfirmedBySubject = context.User.FindFirst("sub")?.Value ?? "unknown";
        statement.BankReceiptConfirmedAtUtc = statement.ReconciledAtUtc;
        var snapshot = new FinancialRegularitySnapshot
        {
            OrganizationId = statement.OrganizationId,
            Scope = TreasuryCodes.RegularityScope.Organization,
            Status = TreasuryCodes.RegularityStatus.UpToDate,
            AsOfDate = statement.CutoffDate,
            SourceReference = $"TREASURY-STATEMENT:{statement.Id}",
            Notes = $"Cuadro {statement.PeriodYear:D4}-{statement.PeriodMonth:D2} conciliado; recepción bancaria {statement.Currency} confirmada por Gran Tesorería."
        };
        db.FinancialRegularitySnapshots.Add(snapshot);
        audit.Add(context, "treasury.statement.reconciled", nameof(TreasuryMonthlyStatement), statement.Id.ToString(),
            statement.OrganizationId, AuditResults.Success, new { totals.ExpectedAmount, totals.PaidAmount, statement.Currency, bankReceiptConfirmed = true, snapshotId = snapshot.Id });
        await db.SaveChangesAsync(cancellationToken);
        return Results.Ok(ToResponse(statement, includeMemberDetail: false));
    }

    private static async Task<IResult> GetAsync(Guid statementId, bool? includeMemberDetail, HttpContext context, PmgmDbContext db,
        IInstitutionalAccessService access, CancellationToken cancellationToken)
    {
        var statement = await db.TreasuryMonthlyStatements.AsNoTracking().Include(x => x.Lines).Include(x => x.Payments)
            .SingleOrDefaultAsync(x => x.Id == statementId, cancellationToken);
        if (statement is null) return Results.NotFound();
        var canManageTreasury = access.CanManageTreasuryRegularity(context.User);
        var canPrepareTreasury = access.CanPrepareTreasuryStatement(context.User, statement.OrganizationId);
        if (!canManageTreasury && !access.CanReadOrganization(context.User, statement.OrganizationId) && !access.CanReadLodgeTreasury(context.User, statement.OrganizationId))
            return Results.Forbid();
        if (access.CanManageTreasuryRegularity(context.User) && !await DynamicGrandTreasuryAccess.AllowsAsync(db, context.User, "view", cancellationToken)) return Results.Forbid();
        if (!access.CanManageTreasuryRegularity(context.User) && !await DynamicTreasuryAccess.AllowsAsync(db, context.User, statement.OrganizationId, "view", cancellationToken)) return Results.Forbid();
        context.Response.Headers.CacheControl = "private, no-store";
        var includeDetails = canManageTreasury ? includeMemberDetail == true : canPrepareTreasury;
        var memberDetails = includeDetails
            ? await GetMemberDetailsAsync(db, statement.Lines, cancellationToken)
            : null;
        return Results.Ok(ToResponse(statement, includeDetails, memberDetails));
    }

    private static bool RequiresAuthorizationReference(string? feeType) =>
        feeType is TreasuryCodes.LodgeFeeType.Spouse or TreasuryCodes.LodgeFeeType.Student or TreasuryCodes.LodgeFeeType.Senior;

    private static async Task<IReadOnlyDictionary<Guid, TreasuryStatementMemberDetail>> GetMemberDetailsAsync(
        PmgmDbContext db,
        IEnumerable<TreasuryMonthlyStatementLine> lines,
        CancellationToken cancellationToken)
    {
        var memberIds = lines.Where(x => x.MemberId.HasValue).Select(x => x.MemberId!.Value).Distinct().ToArray();
        if (memberIds.Length == 0) return new Dictionary<Guid, TreasuryStatementMemberDetail>();
        return await db.Members.AsNoTracking()
            .Where(x => memberIds.Contains(x.Id))
            .Select(x => new TreasuryStatementMemberDetail(x.Id, x.Person.Rut, x.Person.FirstNames, x.Person.LastNames))
            .ToDictionaryAsync(x => x.MemberId, cancellationToken);
    }

    private static object ToResponse(TreasuryMonthlyStatement statement, bool includeMemberDetail = false,
        IReadOnlyDictionary<Guid, TreasuryStatementMemberDetail>? memberDetails = null)
    {
        var totals = TreasuryStatementTotals.Calculate(statement.Lines, statement.Payments);
        var feeBreakdown = statement.Lines
            .GroupBy(x => TreasuryCodes.LodgeFeeType.IsValid(x.AdjustmentType ?? string.Empty)
                ? x.AdjustmentType!
                : TreasuryCodes.LodgeFeeType.Normal)
            .Select(group => new
            {
                feeType = group.Key,
                members = group.Count(),
                amount = group.Sum(x => x.PayableAmount)
            })
            .OrderBy(x => x.feeType)
            .ToList();
        return new
        {
            statement.Id, statement.OrganizationId, statement.PeriodYear, statement.PeriodMonth, statement.CutoffDate,
            statement.Currency, statement.Status, statement.SourceReference, totals.ExpectedAmount, totals.TransferAmount,
            totals.DepositAmount, totals.PaidAmount, totals.DifferenceAmount,
            feeBreakdown,
            unresolvedIdentities = statement.Lines.Count(x => x.IdentityMatchStatus != TreasuryCodes.IdentityMatchStatus.Matched),
            lines = statement.Lines.Select(x => ToLineResponse(x, includeMemberDetail, memberDetails)),
            payments = statement.Payments.Select(x => new { x.Id, x.PaymentMethod, x.PaymentDate, x.Amount,
                x.PayerDisplayName, x.Reference, x.RecordedAtUtc, currency = statement.Currency }),
            statement.SubmittedAtUtc, statement.ReconciledAtUtc, statement.BankReceiptConfirmedBySubject,
            statement.BankReceiptConfirmedAtUtc, statement.ClosedAtUtc
        };
    }

    private static object ToLineResponse(TreasuryMonthlyStatementLine line, bool includeMemberDetail,
        IReadOnlyDictionary<Guid, TreasuryStatementMemberDetail>? memberDetails)
    {
        TreasuryStatementMemberDetail? detail = null;
        if (includeMemberDetail && line.MemberId.HasValue && memberDetails is not null &&
            memberDetails.TryGetValue(line.MemberId.Value, out var found))
            detail = found;
        return new
        {
            line.Id,
            MemberId = includeMemberDetail ? line.MemberId : null,
            MembershipId = includeMemberDetail ? line.MembershipId : null,
            Rut = detail?.Rut,
            FirstNames = detail?.FirstNames,
            LastNames = detail?.LastNames,
            DegreeCodeAtCutoff = includeMemberDetail ? line.DegreeCodeAtCutoff : string.Empty,
            OfficeCodeAtCutoff = includeMemberDetail ? line.OfficeCodeAtCutoff : null,
            line.BaseAmount,
            line.AdjustmentAmount,
            line.PayableAmount,
            contributionType = TreasuryCodes.LodgeFeeType.IsValid(line.AdjustmentType ?? string.Empty)
                ? line.AdjustmentType
                : TreasuryCodes.LodgeFeeType.Normal,
            AdjustmentType = includeMemberDetail ? line.AdjustmentType : null,
            AuthorizationReference = includeMemberDetail ? line.AuthorizationReference : null,
            Observation = includeMemberDetail ? line.Observation : null,
            line.IdentityMatchStatus
        };
    }
}

internal sealed record TreasuryStatementMemberDetail(Guid MemberId, string? Rut, string FirstNames, string LastNames);

public static class TreasuryStatementTotals
{
    public static TreasuryStatementTotalsDto Calculate(IEnumerable<TreasuryMonthlyStatementLine> lines,
        IEnumerable<TreasuryPayment> payments)
    {
        var lineRows = lines.ToList();
        var paymentRows = payments.ToList();
        var expected = lineRows.Sum(x => x.PayableAmount);
        var transfers = paymentRows.Where(x => x.PaymentMethod == TreasuryCodes.PaymentMethod.Transfer).Sum(x => x.Amount);
        var deposits = paymentRows.Where(x => x.PaymentMethod == TreasuryCodes.PaymentMethod.Deposit).Sum(x => x.Amount);
        return new(expected, transfers, deposits, transfers + deposits, expected - transfers - deposits);
    }
}

public sealed record TreasuryStatementTotalsDto(decimal ExpectedAmount, decimal TransferAmount,
    decimal DepositAmount, decimal PaidAmount, decimal DifferenceAmount);
public sealed record CreateTreasuryStatementRequest(int PeriodYear, int PeriodMonth, DateOnly CutoffDate, string? SourceReference);
public sealed record AddTreasuryStatementLineRequest(Guid? MemberId, Guid? MembershipId, string DegreeCodeAtCutoff,
    string? OfficeCodeAtCutoff, decimal BaseAmount, decimal AdjustmentAmount, string? AdjustmentType,
    string? AuthorizationReference, string? Observation, string IdentityMatchStatus);
public sealed record AddTreasuryPaymentRequest(string PaymentMethod, DateOnly PaymentDate, decimal Amount,
    string PayerDisplayName, string? PayerRut, string? Reference);
public sealed record GenerateTreasuryStatementLinesRequest(decimal ApprenticeAmount, decimal FellowcraftAmount, decimal MasterAmount)
{
    public decimal? AmountFor(string degree) => degree switch
    {
        TreasuryCodes.Degree.Apprentice => ApprenticeAmount,
        TreasuryCodes.Degree.Fellowcraft => FellowcraftAmount,
        TreasuryCodes.Degree.Master => MasterAmount,
        _ => null
    };
}
