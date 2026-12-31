namespace PMGM.Api.Modules.DocumentManagement;

/// <summary>Pantallas que leen el mismo catálogo: la Biblioteca Virtual y, en el menú Comunicaciones, la Revista Corporativa y los Boletines.</summary>
public static class LibrarySection
{
    public const string Library = "biblioteca";
    public const string Magazine = "revista";
    public const string Bulletin = "boletin";
    public const string Invalid = "La sección debe ser biblioteca, revista o boletin.";

    /// <summary>Nombres con que se han guardado la revista y el boletín, incluidos los históricos.</summary>
    public static readonly IReadOnlyDictionary<string, string[]> Aliases = new Dictionary<string, string[]>
    {
        ["magazine"] = ["magazine", "magazines", "revista", "revistas"],
        ["bulletin"] = ["bulletin", "bulletins", "boletin", "boletines", "boletín"]
    };

    /// <summary>Sin sección se entrega el catálogo completo, como antes de separar los menús.</summary>
    public static bool IsValid(string? value) => value is null or Library or Magazine or Bulletin;
}
