using System.Globalization;
using System.Reflection;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Localization;
using Microsoft.EntityFrameworkCore;
using PMGM.Api.Data;
using PMGM.Api.Infrastructure;
using PMGM.Api.Modules.Admissions;
using PMGM.Api.Modules.Audit;
using PMGM.Api.Modules.Authorization;
using PMGM.Api.Modules.Bootstrap;
using PMGM.Api.Modules.CandidateIntake;
using PMGM.Api.Modules.Ceremonies;
using PMGM.Api.Modules.Core;
using PMGM.Api.Modules.DocumentManagement;
using PMGM.Api.Modules.ExecutiveReporting;
using PMGM.Api.Modules.FormConfiguration;
using PMGM.Api.Modules.GrandArchive;
using PMGM.Api.Modules.GrandSecretariat;
using PMGM.Api.Modules.Hospitalaria;
using PMGM.Api.Modules.InstitutionalCalendar;
using PMGM.Api.Modules.InstitutionalProjections;
using PMGM.Api.Modules.LodgeInventory;
using PMGM.Api.Modules.LodgeManagement;
using PMGM.Api.Modules.Membership;
using PMGM.Api.Modules.Notifications;
using PMGM.Api.Modules.Privacy;
using PMGM.Api.Modules.RegimenInterior;
using PMGM.Api.Modules.SecretariatOperations;
using PMGM.Api.Modules.Treasury;
using PMGM.Api.Modules.SystemConfiguration;
using PMGM.Api.Modules.UserAccounts;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<PMGM.Api.Infrastructure.WorkshopRetiredExceptionHandler>();
// Support HTTP failure metadata only: bounded in-memory buffer, no payloads or PII.
builder.Services.AddSingleton<SupportDiagnosticBuffer>();
builder.Services.Configure<ForwardedHeadersOptions>(options =>
    TrustedProxyForwarding.Configure(options, builder.Configuration));
builder.Services.AddLocalization();
builder.Services.Configure<RequestLocalizationOptions>(options =>
{
    var supportedCultures = new[] { new CultureInfo("es-CL") };
    options.DefaultRequestCulture = new RequestCulture("es-CL");
    options.SupportedCultures = supportedCultures;
    options.SupportedUICultures = supportedCultures;
});

builder.Services.Configure<DocumentStorageOptions>(
    builder.Configuration.GetSection(DocumentStorageOptions.SectionName));
builder.Services.Configure<DocumentMalwareOptions>(
    builder.Configuration.GetSection(DocumentMalwareOptions.SectionName));

var mainConnectionString = builder.Configuration.GetConnectionString("MainDatabase")
    ?? "Host=localhost;Port=5432;Database=pmgm;Username=pmgm_app;Password=pmgm_dev_only";

builder.Services.AddScoped<CalendarSourceProjectionInterceptor>();
builder.Services.AddDbContext<PmgmDbContext>((services, options) =>
    options.UseNpgsql(mainConnectionString)
        .AddInterceptors(services.GetRequiredService<CalendarSourceProjectionInterceptor>()));
builder.Services.AddDbContext<BootstrapDbContext>(options => options.UseNpgsql(mainConnectionString));
builder.Services.AddDbContext<GrandSecretariatDbContext>(options => options.UseNpgsql(mainConnectionString));
builder.Services.AddDbContext<LodgeManagementDbContext>((services, options) =>
    options.UseNpgsql(mainConnectionString)
        .AddInterceptors(services.GetRequiredService<CalendarSourceProjectionInterceptor>()));
builder.Services.AddDbContext<DocumentManagementDbContext>(options => options.UseNpgsql(mainConnectionString));
builder.Services.AddDbContext<GrandArchiveDbContext>(options => options.UseNpgsql(mainConnectionString));
builder.Services.AddDbContext<NotificationDbContext>(options => options.UseNpgsql(mainConnectionString));
builder.Services.AddDbContext<CalendarDbContext>(options => options.UseNpgsql(mainConnectionString));
builder.Services.AddDbContext<RegimenInteriorDbContext>(options => options.UseNpgsql(mainConnectionString));
builder.Services.AddDbContext<CandidateIntakeDbContext>(options => options.UseNpgsql(mainConnectionString));
builder.Services.AddDbContext<AdmissionsDbContext>(options => options.UseNpgsql(mainConnectionString));

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.Authority = builder.Configuration["Authentication:Authority"];
        options.Audience = builder.Configuration["Authentication:Audience"];
        options.RequireHttpsMetadata = builder.Configuration.GetValue<bool?>("Authentication:RequireHttpsMetadata")
            ?? !builder.Environment.IsDevelopment();
        options.Events = new JwtBearerEvents {
            OnTokenValidated = async ctx =>
            {
                // Configuración por proceso (no controlable desde UI). Al habilitar,
                // cada petición autenticada requiere introspección sin caché.
                // Un fallo del proveedor, token revocado o subject distinto deniega.
                var opts=ctx.HttpContext.RequestServices
                    .GetRequiredService<Microsoft.Extensions.Options.IOptions<AccountIdentityOptions>>().Value;
                if (!opts.RequireLiveTokenIntrospection) return;
                var header=ctx.HttpContext.Request.Headers.Authorization.ToString();
                const string prefix="Bearer ";
                var subject=ctx.Principal?.FindFirst("sub")?.Value ??
                    ctx.Principal?.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
                if (!header.StartsWith(prefix,StringComparison.OrdinalIgnoreCase) ||
                    string.IsNullOrWhiteSpace(subject)) {
                    ctx.Fail("La identidad no se pudo validar en vivo."); return;
                }
                var token=header[prefix.Length..].Trim();
                var introspector=ctx.HttpContext.RequestServices.GetRequiredService<IAccountTokenIntrospector>();
                if (!await introspector.IsActiveAsync(token,subject,ctx.HttpContext.RequestAborted))
                    ctx.Fail("Token no activo o identidad no verificable.");
            }
        };
    });

builder.Services.AddAuthorization();
builder.Services.AddInstitutionalRequestRateLimiting(builder.Configuration);
builder.Services.AddSingleton<IInstitutionalAccessService, InstitutionalAccessService>();
builder.Services.AddScoped<IInstitutionalMemberContextResolver, InstitutionalMemberContextResolver>();
builder.Services.AddScoped<IInstitutionalBootstrapService, InstitutionalBootstrapService>();
builder.Services.AddScoped<PMGM.Api.Modules.Bootstrap.InitialLoadApply.InitialLoadApplyOrchestrator>();
builder.Services.AddSingleton<ICeremonyEligibilityService, CeremonyEligibilityService>();
builder.Services.AddSingleton<IDocumentObjectStore, S3DocumentObjectStore>();
builder.Services.AddSingleton<IDocumentMalwareScanner, ClamAvDocumentMalwareScanner>();
builder.Services.AddScoped<IAuditService, AuditService>();
// Solo configuración confiable del proceso; ningún controlador aporta claves GT.
builder.Services.AddSingleton<AssemblyGrandTreasuryServerTrustRegistry>();
// C11: lectura interna read-only que revalida constancias de GT al consumirlas.
builder.Services.AddScoped<AssemblyTreasurySignedReviewRevalidation>();
builder.Services.AddScoped<FormSchemaVersionStore>();
builder.Services.AddScoped<IPrivacyLegalRuleResolver, PrivacyLegalRuleResolver>();
builder.Services.AddScoped<IInstitutionalNotificationService, InstitutionalNotificationService>();
builder.Services.AddScoped<ICalendarActivityAnnouncer, CalendarActivityAnnouncer>();
builder.Services.AddScoped<PMGM.Api.Modules.PhysicalLibrary.PhysicalLoanNotifier>();
if (!builder.Environment.IsEnvironment("Testing")) builder.Services.AddHostedService<PMGM.Api.Modules.PhysicalLibrary.PhysicalLoanNoticeWorker>();
if (!builder.Environment.IsEnvironment("Testing")) builder.Services.AddHostedService<PMGM.Api.Modules.PhysicalLibrary.PhysicalLoanMailWorker>();
builder.Services.AddScoped<PMGM.Api.Modules.Museum.IMuseumAnnouncer, PMGM.Api.Modules.Museum.MuseumAnnouncer>();
builder.Services.AddScoped<ICalendarAnnouncementOutbox, CalendarAnnouncementOutbox>();
if (!builder.Environment.IsEnvironment("Testing")) builder.Services.AddHostedService<CalendarAnnouncementRetryWorker>();
builder.Services.AddScoped<IInstitutionalCalendarProjectionService, InstitutionalCalendarProjectionService>();
builder.Services.AddScoped<ICalendarGradeVisibilityService, CalendarGradeVisibilityService>();
builder.Services.AddScoped<IInstitutionalCalendarSourceSyncService, InstitutionalCalendarSourceSyncService>();
builder.Services.AddScoped<IExecutiveReportingService, ExecutiveReportingService>();
builder.Services.AddScoped<IRegimenInteriorMemberControlService, RegimenInteriorMemberControlService>();
builder.Services.AddScoped<ITreasuryOrdinaryDuesEligibilityService, TreasuryOrdinaryDuesEligibilityService>();
builder.Services.AddScoped<IRegimenInteriorDataQualityService, RegimenInteriorDataQualityService>();
builder.Services.AddScoped<IDataQualityCaseService, DataQualityCaseService>();
builder.Services.AddScoped<IGrandArchiveService, GrandArchiveService>();
builder.Services.AddScoped<IOfficialDocumentNoticeService, OfficialDocumentNoticeService>();
builder.Services.AddScoped<FirstImplementationSeedService>();
builder.Services.Configure<AccountIdentityOptions>(builder.Configuration.GetSection("UserAccounts:Identity"));
builder.Services.Configure<InitialAccountMailOptions>(builder.Configuration.GetSection("UserAccounts:Mail"));
builder.Services.AddMemoryCache();
builder.Services.AddHttpClient<IAccountIdentityProvider, KeycloakAccountIdentityProvider>(client => client.Timeout = TimeSpan.FromSeconds(30));
builder.Services.AddHttpClient<IAccountTokenIntrospector, KeycloakAccountTokenIntrospector>(client => client.Timeout = TimeSpan.FromSeconds(5));
builder.Services.AddSingleton<SystemMailCredentialVault>();
builder.Services.AddSingleton<ISystemMailSender, SystemMailSender>();
builder.Services.AddScoped<IInitialAccountMail, InitialAccountMail>();

if (!builder.Environment.IsEnvironment("Testing")) builder.Services.AddHostedService<HospitalariaContributionWorker>();

var app = builder.Build();

// Ejecutor efímero BD2: reutiliza los nueve DbContexts y abandona el proceso sin servir HTTP.
// El runtime de API usa Database:ApplyMigrationsOnStartup=false y credenciales DML.
var migrationsOnly = builder.Configuration.GetValue<bool>("Database:RunMigrationsAndExit");
if (migrationsOnly && !builder.Configuration.GetValue<bool>("Database:ApplyMigrationsOnStartup"))
    throw new InvalidOperationException("El modo de migración requiere Database:ApplyMigrationsOnStartup=true.");

if (builder.Configuration.GetValue<bool>("Database:ApplyMigrationsOnStartup"))
{
    await using var scope = app.Services.CreateAsyncScope();
    var db = scope.ServiceProvider.GetRequiredService<PmgmDbContext>();
    await db.Database.MigrateAsync();
    // #752: Las votaciones anónimas y ProcedureNumber pertenecen a este
    // DbContext; su migración depende de core.lodge_meetings, creada arriba.
    // Mantener en el migrador de uso único (DDL), nunca en la API DML runtime.
    var lodgeDb = scope.ServiceProvider.GetRequiredService<LodgeManagementDbContext>();
    await lodgeDb.Database.MigrateAsync();
    var bootstrapDb = scope.ServiceProvider.GetRequiredService<BootstrapDbContext>();
    await bootstrapDb.Database.MigrateAsync();
    var documentDb = scope.ServiceProvider.GetRequiredService<DocumentManagementDbContext>();
    await documentDb.Database.MigrateAsync();
    var grandArchiveDb = scope.ServiceProvider.GetRequiredService<GrandArchiveDbContext>();
    await grandArchiveDb.Database.MigrateAsync();
    var notificationDb = scope.ServiceProvider.GetRequiredService<NotificationDbContext>();
    await notificationDb.Database.MigrateAsync();
    var calendarDb = scope.ServiceProvider.GetRequiredService<CalendarDbContext>();
    await calendarDb.Database.MigrateAsync();
    var regimenInteriorDb = scope.ServiceProvider.GetRequiredService<RegimenInteriorDbContext>();
    await regimenInteriorDb.Database.MigrateAsync();
    var candidateIntakeDb = scope.ServiceProvider.GetRequiredService<CandidateIntakeDbContext>();
    await candidateIntakeDb.Database.MigrateAsync();
    var admissionsDb = scope.ServiceProvider.GetRequiredService<AdmissionsDbContext>();
    await admissionsDb.Database.MigrateAsync();
}

// No iniciar workers, rutas, listeners ni datos demo en un contenedor migrador one-shot.
if (migrationsOnly) return;

if (builder.Configuration.GetValue<bool>("DemoData:Enabled"))
{
    if (app.Environment.IsProduction())
        throw new InvalidOperationException("DemoData:Enabled nunca puede utilizarse en Production.");

    await using var scope = app.Services.CreateAsyncScope();
    await scope.ServiceProvider.GetRequiredService<FirstImplementationSeedService>().SeedAsync();
}

// IP normalizada para auditoría y partición de rate limits. Solo proxies de confianza explícita.
app.UseForwardedHeaders();
// Resolve the framework route template before support diagnostics. Explicit
// routing lets us snapshot the template before the exception handler clears
// endpoint metadata; raw paths and route parameters are never logged.
app.UseRouting();
// Capture the final HTTP error status after exception handling, without raw logs.
app.UseMiddleware<SupportDiagnosticMiddleware>();
app.UseExceptionHandler();
app.UseRequestLocalization();
app.UseAuthentication();
app.UseMiddleware<SupportViewAsMiddleware>();
app.UseMiddleware<LibraryDegreeAccessMiddleware>();
app.UseMiddleware<DynamicScopeExpansionMiddleware>();
app.UseMiddleware<DynamicRoleConferralMiddleware>();
app.UseMiddleware<OfficeRoleConferralMiddleware>();
// #1035 T2c: va DESPUÉS de las expansiones dinámicas para ver el conjunto final de ámbitos.
app.UseMiddleware<RetiredWorkshopScopeMiddleware>();
app.UseAuthorization();
app.UseRateLimiter();
app.UseMiddleware<CandidatePublishedLockMiddleware>();
app.UseMiddleware<CandidateInitiationAuthorizationGuardMiddleware>();
app.UseMiddleware<AdmissionCeremonyAuthorizationGuardMiddleware>();
app.UseMiddleware<GrandMasterCeremonyAuthorizationGuardMiddleware>();

var apiVersion = typeof(Program).Assembly
    .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?
    .InformationalVersion
    .Split('+', 2)[0]
    ?? "0.0.0-unknown";

app.MapGet("/health/live", () => Results.Ok(new { status = "ok", service = "PMGM.Api" }));
app.MapGet("/health/ready", async (PmgmDbContext db, CancellationToken cancellationToken) =>
    await db.Database.CanConnectAsync(cancellationToken)
        ? Results.Ok(new { status = "ready", database = "postgresql" })
        : Results.StatusCode(StatusCodes.Status503ServiceUnavailable));

app.MapGet("/api/system/info", () => Results.Ok(new
{
    project = "Proyecto Centenario — Modernización Gran Logia Mixta de Chile",
    api = "PMGM.Api",
    version = apiVersion,
    runtime = ".NET 10",
    culture = "es-CL",
    institutionalTimeZone = "America/Santiago",
    defaultCurrency = "CLP"
}));

var api = app.MapGroup("").AddEndpointFilterFactory((context, next) =>
{
    var filter = new DynamicViewAccessFilter(context.MethodInfo.Name);
    return invocation => filter.InvokeAsync(invocation, next);
});
api.MapSessionEndpoints();
api.MapBootstrapEndpoints();
api.MapInitialLoadTemplateEndpoints();
api.MapInitialLoadWindowStatusEndpoints();
api.MapOrganizationEndpoints();
api.MapLodgeSummaryAccessEndpoints();
api.MapMembershipEndpoints();
api.MapInstitutionalStatusEndpoints();
api.MapMemberSelfEndpoints();
api.MapMemberPhotoEndpoints();
api.MapTransferEndpoints();
api.MapWithdrawalEndpoints();
api.MapMemberRegistrationEndpoints();
api.MapRegimenInteriorEndpoints();
api.MapRegimenInteriorMemberControlEndpoints();
api.MapRegimenInteriorDataQualityEndpoints();
api.MapDataQualityCaseEndpoints();
api.MapExecutiveReportingEndpoints();
api.MapTreasuryEndpoints();
api.MapLodgeTreasuryEndpoints();
api.MapLodgeHospitalariaEndpoints();
api.MapHospitalariaEndpoints();
api.MapInstitutionalRegularityProjectionEndpoints();
api.MapCandidateIntakeEndpoints();
api.MapCandidateFormCaptureEndpoints();
api.MapCandidateWorkshopIntakeEndpoints();
api.MapCandidateWorkflowEndpoints();
api.MapAdmissionEndpoints();
api.MapAdmissionLodgeDecisionEndpoints();
api.MapAdmissionNormativeEndpoints();
api.MapAdmissionCeremonyEndpoints();
api.MapCeremonyEndpoints();
api.MapGrandMasterCeremonyEndpoints();
api.MapCandidatePublicationEndpoints();
api.MapCeremonyReviewQueueEndpoints();
api.MapGrandSecretariatEndpoints();
api.MapCeremonyReviewDecisionEndpoints();
api.MapCeremonyProtocolEndpoints();
    api.MapSpaceRequestEndpoints();
api.MapGrandSecretariatQueryEndpoints();
api.MapGrandSecretariatCeremonyQueueEndpoints();
api.MapLodgeManagementEndpoints();
api.MapSecretariatOperationsEndpoints();
api.MapOrderOfficeEndpoints();
api.MapLodgeCouncilEndpoints();
api.MapLodgeInstructionEndpoints();
api.MapLodgeInventoryEndpoints();
api.MapDocumentManagementEndpoints();
api.MapMemberWorkPaperEndpoints();
api.MapWorkPaperReviewEndpoints();
api.MapLibraryManagedPublicationEndpoints();
api.MapDocumentManagementQueryEndpoints();
api.MapDocumentContentEndpoints();
api.MapLibraryCoverEndpoints();
api.MapDocumentContentRecoveryEndpoints();
api.MapLibraryCatalogEndpoints();
api.MapLibraryAccessPolicyEndpoints();
api.MapLibraryCatalogMetadataEndpoints();
api.MapLibraryCategoryEndpoints();
api.MapGrandArchiveEndpoints();
api.MapNotificationEndpoints();
api.MapInstitutionalCalendarEndpoints();
api.MapInstitutionalCalendarSourceEndpoints();
api.MapPrivacyEndpoints();
api.MapPrivacyRetentionEndpoints();
api.MapPrivacyRiskEndpoints();
api.MapPrivacyProcessorEndpoints();
api.MapPrivacyProcessorLifecycleEndpoints();
api.MapPrivacyLegalRuleEndpoints();
api.MapPrivacyWorkflowEndpoints();
api.MapSystemConfigurationEndpoints();
api.MapSystemMailConfigurationEndpoints();
api.MapWorkshopRegistryEndpoints();
api.MapFormSchemaAdministrationEndpoints();
api.MapUserAccountEndpoints();
PMGM.Api.Modules.Museum.MuseumEndpoints.MapMuseumEndpoints(api);
PMGM.Api.Modules.PhysicalLibrary.PhysicalLibraryEndpoints.MapPhysicalLibraryEndpoints(api);
PMGM.Api.Modules.ModuleBanners.ModuleBannerEndpoints.MapModuleBannerEndpoints(api);
PMGM.Api.Modules.RegionalDelegates.RegionalDelegateEndpoints.MapRegionalDelegateEndpoints(api);
PMGM.Api.Modules.RegionalDelegates.RegionalDelegateWorkshopEndpoints.MapRegionalDelegateWorkshopEndpoints(api);
api.MapSupportViewAsEndpoints();
api.MapSupportCorrectionEndpoints();
api.MapDynamicAccessEndpoints();
api.MapDocumentAreaCollaboratorEndpoints();
api.MapAuditLogEndpoints();
api.MapSupportDiagnosticEndpoints();
api.MapSupportLodgeDataHealthEndpoints();
api.MapQaSyntheticPlanEndpoints();

api.MapViewAccessEndpoints();

app.Run();

public partial class Program;
