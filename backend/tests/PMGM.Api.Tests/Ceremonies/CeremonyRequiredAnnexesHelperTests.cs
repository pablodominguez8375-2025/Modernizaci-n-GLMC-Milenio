using PMGM.Api.Modules.Ceremonies;
using PMGM.Api.Modules.GrandSecretariat;
using Xunit;

namespace PMGM.Api.Tests.Ceremonies;

public sealed class CeremonyRequiredAnnexesHelperTests
{
    [Fact]
    public void No_aplica_a_aumento_de_salario_ni_exaltacion()
    {
        Assert.Null(CeremonyRequiredAnnexes.MissingLabels(CeremonyCodes.Type.WageIncrease, "Chile", "santiago", null, []));
        Assert.Null(CeremonyRequiredAnnexes.MissingLabels(CeremonyCodes.Type.Exaltation, "Chile", "santiago", null, []));
    }

    [Theory]
    [InlineData(CeremonyCodes.Type.Affiliation)]
    [InlineData(CeremonyCodes.Type.Incorporation)]
    public void Afiliacion_e_incorporacion_tambien_exigen_el_formulario(string type)
        => Assert.Contains(CeremonyRequiredAnnexes.MissingLabels(type, "Chile", "santiago", null, [])!,
            x => x.Contains("Formulario de Solicitud de Ceremonias"));

    [Fact]
    public void Solo_la_incorporacion_exige_los_documentos_legalizados_de_la_Obediencia()
    {
        Assert.Contains(CeremonyRequiredAnnexes.MissingLabels(CeremonyCodes.Type.Incorporation, "Chile", "santiago", null, [])!,
            x => x.Contains("legalizados"));
        Assert.DoesNotContain(CeremonyRequiredAnnexes.MissingLabels(CeremonyCodes.Type.Affiliation, "Chile", "santiago", null, [])!,
            x => x.Contains("legalizados"));
    }

    [Fact]
    public void Sin_nada_cargado_faltan_todos_los_obligatorios()
    {
        var missing = CeremonyRequiredAnnexes.MissingLabels(CeremonyCodes.Type.Initiation, "Chile", "santiago", null, [])!;
        var required = CeremonyProtocolPolicy.RequiredAnnexes("Chile", "santiago", CeremonyCodes.Type.Initiation).Count(x => x.Required);
        Assert.Equal(required, missing.Count);
        Assert.Contains(missing, x => x.Contains("Formulario de Solicitud de Ceremonias"));
    }

    [Fact]
    public void Archivos_subidos_o_registro_presente_cuentan_como_cargados()
    {
        var all = CeremonyProtocolPolicy.RequiredAnnexes("Chile", "santiago", CeremonyCodes.Type.Initiation).Where(x => x.Required).ToList();
        var uploaded = all.Take(all.Count - 1).Select(x => x.Code).ToList();
        var last = all[^1];
        Assert.Single(CeremonyRequiredAnnexes.MissingLabels(CeremonyCodes.Type.Initiation, "Chile", "santiago", null, uploaded)!);
        var notes = System.Text.Json.JsonSerializer.Serialize(new[] { new ProtocolAnnexState(last.Code, true, "ref") });
        Assert.Empty(CeremonyRequiredAnnexes.MissingLabels(CeremonyCodes.Type.Initiation, "Chile", "santiago", notes, uploaded)!);
    }
}
