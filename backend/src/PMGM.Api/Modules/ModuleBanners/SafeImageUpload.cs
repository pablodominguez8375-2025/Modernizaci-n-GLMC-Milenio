using Microsoft.EntityFrameworkCore;
using PMGM.Api.Data;
using PMGM.Api.Modules.Audit;
using PMGM.Api.Modules.DocumentManagement;

namespace PMGM.Api.Modules.ModuleBanners;

/// <summary>
/// Lectura segura de una imagen subida (portadas de libro y encabezados de módulo): solo PNG o JPG, tamaño limitado,
/// firma real del archivo y análisis antimalware, igual que las fotografías del Museo. No guarda nada: entrega el contenido
/// ya validado o la respuesta de rechazo.
/// </summary>
public static class SafeImageUpload
{
    public const long MaxBannerBytes = 5 * 1024 * 1024;
    public const long MaxCoverBytes = 1024 * 1024;
    public const int MaxAltLength = 200;

    public sealed record Accepted(MemoryStream Content, string ContentType, string Sha256);

    public static bool IsImage(string? contentType) => contentType is "image/png" or "image/jpeg";

    /// <summary>Texto alternativo: obligatorio solo si hay imagen; sin caracteres de control.</summary>
    public static string? ValidateAlt(string? alt)
    {
        var text = alt?.Trim() ?? "";
        if (text.Length is < 3 or > MaxAltLength || text.Any(char.IsControl)) return $"Describa la imagen en 3 a {MaxAltLength} caracteres, para quienes no pueden verla.";
        return null;
    }

    public static async Task<(Accepted? Image, IResult? Rejection)> ReadAsync(
        HttpContext http, PmgmDbContext db, IDocumentMalwareScanner scanner, long maxBytes, string auditPrefix, string entity, string entityId, CancellationToken ct)
    {
        var contentType = DocumentContentTypePolicy.Normalize(http.Request.ContentType);
        if (!IsImage(contentType))
            return (null, Results.Json(new { message = "Suba una imagen PNG o JPG." }, statusCode: StatusCodes.Status415UnsupportedMediaType));
        var length = http.Request.ContentLength;
        if (length is null) return (null, Results.Json(new { message = "La carga requiere Content-Length." }, statusCode: StatusCodes.Status411LengthRequired));
        if (length <= 0) return (null, Results.BadRequest(new { message = "El archivo está vacío." }));
        if (length > maxBytes)
            return (null, Results.Json(new { message = $"La imagen excede {maxBytes / (1024 * 1024.0):0.#} MB." }, statusCode: StatusCodes.Status413PayloadTooLarge));

        var buffer = new MemoryStream((int)length.Value);
        await http.Request.Body.CopyToAsync(buffer, ct);
        if (buffer.Length != length || buffer.Length > maxBytes)
            return (null, Results.BadRequest(new { message = "El tamaño recibido no coincide con el tamaño declarado." }));

        buffer.Position = 0;
        if (!await DocumentContentTypePolicy.MatchesContentAsync(buffer, contentType!, ct))
        {
            db.AuditEvents.Add(AuditEventFactory.Create(http, $"{auditPrefix}.firma_rechazada", entity, entityId, null, AuditResults.Rejected, new { ExpectedContentType = contentType }));
            await db.SaveChangesAsync(ct);
            return (null, Results.Json(new { message = "El contenido del archivo no coincide con su tipo." }, statusCode: StatusCodes.Status415UnsupportedMediaType));
        }

        DocumentMalwareScanResult scan;
        try
        {
            buffer.Position = 0;
            scan = await scanner.ScanAsync(buffer, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return (null, Results.Json(new { message = "No fue posible analizar el archivo. Intente nuevamente más tarde." }, statusCode: StatusCodes.Status503ServiceUnavailable));
        }

        if (!scan.IsClean)
        {
            db.AuditEvents.Add(AuditEventFactory.Create(http, $"{auditPrefix}.antimalware_rechazado", entity, entityId, null, AuditResults.Rejected, new { }));
            await db.SaveChangesAsync(ct);
            return (null, Results.Json(new { message = "El archivo fue rechazado por el análisis de seguridad." }, statusCode: StatusCodes.Status422UnprocessableEntity));
        }

        buffer.Position = 0;
        var integrity = await DocumentContentIntegrity.ComputeAsync(buffer, ct);
        buffer.Position = 0;
        return (new Accepted(buffer, contentType!, integrity.Sha256), null);
    }
}
