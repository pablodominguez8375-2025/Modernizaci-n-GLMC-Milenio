using System.Text.Json;
using PMGM.Api.Modules.Ceremonies;

namespace PMGM.Api.Modules.GrandSecretariat;

public static class CeremonyProtocolPolicy
{
    public const string AnnexValidationType = "ceremony_protocol_annexes";

    public static bool Applies(string ceremonyType)
        => ceremonyType is CeremonyCodes.Type.WageIncrease or CeremonyCodes.Type.Exaltation;

    /// <summary>Tipos que admiten anexos del Protocolo 2026 (el Protocolo los aplica «según corresponda» a las cinco ceremonias).</summary>
    public static bool AcceptsAnnexes(string ceremonyType)
        => Applies(ceremonyType) || ceremonyType is CeremonyCodes.Type.Initiation or CeremonyCodes.Type.Affiliation or CeremonyCodes.Type.Incorporation;

    public const long MaxAnnexFileBytes = 15 * 1024 * 1024;

    public static IReadOnlyList<CeremonyProtocolAnnex> RequiredAnnexes(string? country, string? oriente, string? ceremonyType)
    {
        var annexes = RequiredAnnexes(country, oriente).ToList();
        if (ceremonyType is CeremonyCodes.Type.Initiation or CeremonyCodes.Type.Affiliation or CeremonyCodes.Type.Incorporation)
        {
            var chile = string.Equals(country?.Trim(), "Chile", StringComparison.OrdinalIgnoreCase) || string.IsNullOrWhiteSpace(country);
            annexes.Insert(0, new("formulario_solicitud_ceremonias", "Formulario de Solicitud de Ceremonias 2026", true, null));
            if (ceremonyType == CeremonyCodes.Type.Incorporation)
                annexes.Insert(1, new("documentos_legalizados_obediencia",
                    "Documentos legalizados por la Obediencia de procedencia (fecha, logia y Obediencia de iniciación, aumento de salario y exaltación, y grado)", true, null));
            else
                annexes.Insert(3, new("fondo_defuncion_incorporacion", "Incorporación al Fondo de Defunción (personas menores de 70 años)", false,
                    chile ? "Sólo logias de Chile, iniciación o afiliación de personas menores de 70 años" : "Sólo logias de Chile"));
        }
        return annexes;
    }

    public static IReadOnlyList<CeremonyProtocolAnnex> RequiredAnnexes(string? country, string? oriente)
    {
        var chile = string.Equals(country?.Trim(), "Chile", StringComparison.OrdinalIgnoreCase) ||
                    string.IsNullOrWhiteSpace(country);
        var santiago = string.Equals(oriente?.Trim(), "santiago", StringComparison.OrdinalIgnoreCase);
        return
        [
            new("taller_ultimo_pago_cuota", "Cuadro del Taller del último pago y comprobante de la cuota mensual", true, null),
            new("derecho_ceremonia_beneficiario", "Comprobante del derecho de la ceremonia con nombre del beneficiario", true, null),
            new("fondo_defuncion_reposiciones", "Reposiciones del Fondo de Defunción", chile, chile ? null : "Sólo logias de Chile"),
            new("cuota_hospitalidad", "Cuota de Hospitalidad", santiago, santiago ? null : "Sólo logias de Santiago"),
            new("antecedentes_cedula", "Certificado de antecedentes y cédula de identidad", true, null),
            new("decreto_1719_extranjero", "Decreto n.º 1719", false, "Sólo si la persona es extranjera")
        ];
    }

    public static IReadOnlyDictionary<string, ProtocolAnnexState> Parse(string? notes)
    {
        if (string.IsNullOrWhiteSpace(notes)) return new Dictionary<string, ProtocolAnnexState>();
        try
        {
            var values = JsonSerializer.Deserialize<List<ProtocolAnnexState>>(notes);
            return values?.Where(x => !string.IsNullOrWhiteSpace(x.Code))
                .GroupBy(x => x.Code, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(x => x.Key, x => x.Last(), StringComparer.OrdinalIgnoreCase)
                ?? new Dictionary<string, ProtocolAnnexState>();
        }
        catch (JsonException) { return new Dictionary<string, ProtocolAnnexState>(); }
    }
}

public sealed record CeremonyProtocolAnnex(string Code, string Label, bool Required, string? Condition);
public sealed record ProtocolAnnexState(string Code, bool Present, string? Reference);
