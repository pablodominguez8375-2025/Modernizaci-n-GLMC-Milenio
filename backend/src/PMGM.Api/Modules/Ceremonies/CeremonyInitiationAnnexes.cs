using PMGM.Api.Modules.GrandSecretariat;

namespace PMGM.Api.Modules.Ceremonies;

/// <summary>Anexos obligatorios de la Plancha de iniciación que aún faltan (misma regla en la bandeja y en /autorizar).</summary>
public static class CeremonyInitiationAnnexes
{
    public static IReadOnlyList<string>? MissingLabels(
        string ceremonyType, string? country, string? oriente, string? registeredNotes, IReadOnlyCollection<string> uploadedCodes)
    {
        if (ceremonyType != CeremonyCodes.Type.Initiation) return null;
        var registered = CeremonyProtocolPolicy.Parse(registeredNotes);
        return CeremonyProtocolPolicy.RequiredAnnexes(country, oriente, ceremonyType)
            .Where(a => a.Required && !uploadedCodes.Contains(a.Code) && !(registered.TryGetValue(a.Code, out var st) && st.Present))
            .Select(a => a.Label).ToList();
    }
}
