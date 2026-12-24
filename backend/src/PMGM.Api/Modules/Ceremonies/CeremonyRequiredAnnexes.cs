using PMGM.Api.Modules.GrandSecretariat;

namespace PMGM.Api.Modules.Ceremonies;

/// <summary>Anexos obligatorios del Protocolo 2026 que aún faltan en iniciación, afiliación e incorporación (misma regla en la bandeja y en /autorizar).</summary>
public static class CeremonyRequiredAnnexes
{
    public static IReadOnlyList<string>? MissingLabels(
        string ceremonyType, string? country, string? oriente, string? registeredNotes, IReadOnlyCollection<string> uploadedCodes)
    {
        if (ceremonyType is not (CeremonyCodes.Type.Initiation or CeremonyCodes.Type.Affiliation or CeremonyCodes.Type.Incorporation)) return null;
        var registered = CeremonyProtocolPolicy.Parse(registeredNotes);
        return CeremonyProtocolPolicy.RequiredAnnexes(country, oriente, ceremonyType)
            .Where(a => a.Required && !uploadedCodes.Contains(a.Code) && !(registered.TryGetValue(a.Code, out var st) && st.Present))
            .Select(a => a.Label).ToList();
    }
}
