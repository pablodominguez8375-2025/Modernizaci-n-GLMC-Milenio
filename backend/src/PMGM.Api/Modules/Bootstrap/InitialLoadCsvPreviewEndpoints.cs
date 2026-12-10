using System.Text.Json;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using PMGM.Api.Modules.Authorization;
using PMGM.Api.Modules.Bootstrap.Entities;

namespace PMGM.Api.Modules.Bootstrap;

/// <summary>
/// #694: protected, bounded and ephemeral validation of the three uploaded CSV
/// texts. Juridical review is external to the software, not an API permission.
/// This phase NEVER imports rows or changes the load window. In particular,
/// passing this preview cannot be used as an authorization to apply.
/// </summary>
public static class InitialLoadCsvPreviewEndpoints
{
    private const int MaxRequestBytes = 2_500_000;
    private const int ReadBufferBytes = 16_384;

    public static async Task<IResult> PreviewAsync(
        HttpContext context,
        IInstitutionalAccessService access,
        BootstrapDbContext db,
        IConfiguration configuration,
        CancellationToken cancellationToken)
    {
        context.Response.Headers.CacheControl = "private, no-store";
        context.Response.Headers.Pragma = "no-cache";

        // Only a server-registered unique Master with issuer-bound JWT may
        // handle personal data. Roles in a forged HTTP body are never trusted.
        var authentication = await context.AuthenticateAsync(JwtBearerDefaults.AuthenticationScheme);
        if (!authentication.Succeeded || authentication.Principal is null)
            return Results.Forbid();
        if (!InitialLoadWindowStatusEndpoints.IsRegisteredMaster(
                authentication.Principal, access, configuration))
            return InitialLoadWindowStatusEndpoints.ForbidMaster(
                authentication.Principal, access, configuration);

        // Once closed, the initial-load channel is permanently sealed.
        // A nonpersistent dry-run is possible before opening; a real import is not.
        var window = await InitialLoadWindowStatusReader.ReadAsync(db, cancellationToken);
        if (window.Status == InitialLoadWindowStatusReader.Unavailable)
            return Results.StatusCode(StatusCodes.Status503ServiceUnavailable);
        if (window.Status == InitialLoadWindow.Closed)
            return Results.Conflict(new { code = "INITIAL_LOAD_CLOSED" });

        if (context.Request.ContentType is null ||
            !context.Request.ContentType.StartsWith(
                "application/json", StringComparison.OrdinalIgnoreCase))
            return Results.StatusCode(StatusCodes.Status415UnsupportedMediaType);
        if (context.Request.ContentLength is > MaxRequestBytes)
            return Results.StatusCode(StatusCodes.Status413PayloadTooLarge);

        // Never log the body. A bounded read also guards chunked transfers
        // where Content-Length was omitted by the client.
        await using var body = new MemoryStream();
        var buffer = new byte[ReadBufferBytes];
        while (true)
        {
            var read = await context.Request.Body.ReadAsync(buffer, cancellationToken);
            if (read == 0) break;
            if (body.Length + read > MaxRequestBytes)
                return Results.StatusCode(StatusCodes.Status413PayloadTooLarge);
            body.Write(buffer, 0, read);
        }

        Dictionary<string, string>? files;
        try
        {
            files = JsonSerializer.Deserialize<Dictionary<string, string>>(
                body.ToArray(), new JsonSerializerOptions { MaxDepth = 4 });
        }
        catch (JsonException)
        {
            return Results.BadRequest(new { code = "INVALID_CSV_PAYLOAD" });
        }
        if (files is null)
            return Results.BadRequest(new { code = "INVALID_CSV_PAYLOAD" });

        // Codes, field names and row indices only; NEVER echo cell values.
        // No temporary file, persisted draft, row write or credential required.
        var officeCodes = await OfficeCatalogReader.ActiveCodesAsync(db, cancellationToken);
        // Revisión parcial: 1 o 2 archivos. Solo informa; nunca es aplicable ni emite recibo.
        var partial = files.Count is >= 1 and < 3;
        var result = InitialLoadCsvPreviewPolicy.Inspect(files, officeCodes, partial);
        var findings = result.Findings.ToList();
        var valid = result.Valid;
        if (valid)
        {
            foreach (var sheet in new[] { "Talleres.csv", "Hermanos.csv" })
            {
                if (partial && !files.ContainsKey(sheet)) continue;
                if (!result.DataRowCounts.TryGetValue(sheet, out var count) || count == 0)
                {
                    valid = false;
                    findings.Add(new InitialLoadCsvPreviewPolicy.Finding(
                        sheet, 1, "rows", "REQUIRED_ROWS"));
                }
            }
        }

        // Same eligibility rule as the apply endpoint: a readable preview can still be NOT applicable.
        var sheets = valid && !partial ? InitialLoadCsvPreviewPolicy.TryParseSheets(files) : null;
        var applicability = InitialLoadApply.InitialLoadApplicabilityPolicy.Inspect(sheets, officeCodes);
        string? receipt = null;
        DateTimeOffset? receiptExpires = null;
        if (valid && !partial && applicability.Applicable && InitialLoadApply.InitialLoadApplyEndpoint.IsEnabled(configuration))
        {
            var issued = InitialLoadPreflightReceiptPolicy.Issue(
                files, InitialLoadApply.InitialLoadApplyEndpoint.ReceiptSecret(configuration), DateTimeOffset.UtcNow, officeCodes);
            receipt = issued?.Token;
            receiptExpires = issued?.ExpiresAtUtc;
        }

        return Results.Ok(new
        {
            applicable = valid && !partial && applicability.Applicable,
            partial,
            missingFiles = partial
                ? InitialLoadTemplateEndpoints.Sheets.Select(s => s.Name).Where(n => !files.ContainsKey(n)).ToArray()
                : Array.Empty<string>(),
            applyBlockers = valid ? applicability.Blockers.Take(100).ToArray() : [],
            receipt,
            receiptExpiresAtUtc = receiptExpires,
            valid,
            structuralValidationPassed = valid,
            databaseReconciliationPerformed = false, // CSV-only preview; no Organization lookup.
            canApply = receipt is not null && window.Status == InitialLoadWindow.Open, // Eligible batch, live receipt and open window; server still revalidates.
            writesPerformed = 0,
            status = partial
                ? (valid ? "PARTIAL_VALID" : "PARTIAL_REQUIRES_CORRECTION")
                : (valid ? "PREVIEW_VALID" : "PREVIEW_REQUIRES_CORRECTION"),
            dataRowCounts = result.DataRowCounts,
            findings
        });
    }
}
