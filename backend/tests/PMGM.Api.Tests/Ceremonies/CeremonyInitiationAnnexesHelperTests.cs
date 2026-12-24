using PMGM.Api.Modules.Ceremonies;
using PMGM.Api.Modules.GrandSecretariat;
using Xunit;

namespace PMGM.Api.Tests.Ceremonies;

public sealed class CeremonyInitiationAnnexesHelperTests
{
    [Fact]
    public void Solo_aplica_a_iniciacion()
        => Assert.Null(CeremonyInitiationAnnexes.MissingLabels(CeremonyCodes.Type.WageIncrease, "Chile", "santiago", null, []));

    [Fact]
    public void Sin_nada_cargado_faltan_todos_los_obligatorios()
    {
        var missing = CeremonyInitiationAnnexes.MissingLabels(CeremonyCodes.Type.Initiation, "Chile", "santiago", null, [])!;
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
        Assert.Single(CeremonyInitiationAnnexes.MissingLabels(CeremonyCodes.Type.Initiation, "Chile", "santiago", null, uploaded)!);
        var notes = System.Text.Json.JsonSerializer.Serialize(new[] { new ProtocolAnnexState(last.Code, true, "ref") });
        Assert.Empty(CeremonyInitiationAnnexes.MissingLabels(CeremonyCodes.Type.Initiation, "Chile", "santiago", notes, uploaded)!);
    }
}
