namespace PMGM.Api.Modules.ModuleBanners;

/// <summary>Módulos cuyo encabezado edita su administrador: título fijo, párrafo e imagen de fondo.</summary>
public static class ModuleBannerKeys
{
    public const string VirtualLibrary = "biblioteca-virtual";
    public const string PhysicalLibrary = "biblioteca-fisica";
    public const string Museum = "museo";
    public const string OfficialDocuments = "documentos-oficiales";
    public const string Communications = "comunicaciones";
    public static readonly string[] All = [VirtualLibrary, PhysicalLibrary, Museum, OfficialDocuments, Communications];
    public const int MaxParagraph = 400;
}

/// <summary>Encabezado personalizado de un módulo. Sin fila, o sin imagen, el módulo usa su texto y su azul institucional.</summary>
public sealed class ModuleBanner
{
    public required string ModuleKey { get; init; }
    public string? Paragraph { get; set; }
    public string? ImageObjectKey { get; set; }
    public string? ImageContentType { get; set; }
    public string? ImageSha256 { get; set; }
    public string? ImageAlt { get; set; }
    /// <summary>Cambia con cada imagen nueva: el navegador la vuelve a pedir y no muestra la anterior.</summary>
    public int ImageVersion { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public string? UpdatedBySubject { get; set; }
}
