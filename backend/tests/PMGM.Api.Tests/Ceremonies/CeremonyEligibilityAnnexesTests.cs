using PMGM.Api.Modules.Ceremonies;
using Xunit;

namespace PMGM.Api.Tests.Ceremonies;

public sealed class CeremonyEligibilityAnnexesTests
{
    private static CeremonyEligibilityDecision Evaluate(IReadOnlyList<string>? missing, string type = CeremonyCodes.Type.Initiation)
        => CeremonyEligibilityPolicy.Evaluate(
            type, "approved", "approved", "approved", "approved",
            new CandidatePublicationEvidence(Guid.NewGuid(), CeremonyCodes.PublicationStatus.Published, 15, 15, "r"),
            candidateFinalBallotStatus: "approved",
            missingAnnexes: missing);

    [Fact]
    public void Faltan_anexos_deja_la_iniciacion_observada_y_nombra_lo_que_falta()
    {
        var decision = Evaluate(["Formulario de Solicitud de Ceremonias 2026"]);
        var req = Assert.Single(decision.Requirements, x => x.Code == CeremonyEligibilityPolicy.AnnexesRequirementCode);
        Assert.Equal(CeremonyCodes.ValidationStatus.Observed, req.Status);
        Assert.Contains("Formulario de Solicitud de Ceremonias 2026", req.Reason);
        Assert.False(decision.CanAuthorize);
    }

    [Fact]
    public void Con_todos_los_anexos_la_iniciacion_cumple()
    {
        var decision = Evaluate([]);
        Assert.Equal(CeremonyCodes.ValidationStatus.Approved,
            Assert.Single(decision.Requirements, x => x.Code == CeremonyEligibilityPolicy.AnnexesRequirementCode).Status);
    }

    [Fact]
    public void Sin_evaluar_anexos_no_se_agrega_el_requisito()
    {
        Assert.DoesNotContain(Evaluate(null).Requirements, x => x.Code == CeremonyEligibilityPolicy.AnnexesRequirementCode);
        Assert.DoesNotContain(Evaluate(null, CeremonyCodes.Type.WageIncrease).Requirements,
            x => x.Code == CeremonyEligibilityPolicy.AnnexesRequirementCode);
    }

    [Theory]
    [InlineData(CeremonyCodes.Type.Affiliation)]
    [InlineData(CeremonyCodes.Type.Incorporation)]
    public void Afiliacion_e_incorporacion_con_anexos_faltantes_quedan_observadas(string type)
    {
        var decision = Evaluate(["Formulario de Solicitud de Ceremonias 2026"], type);
        Assert.Equal(CeremonyCodes.ValidationStatus.Observed,
            Assert.Single(decision.Requirements, x => x.Code == CeremonyEligibilityPolicy.AnnexesRequirementCode).Status);
        Assert.False(decision.CanAuthorize);
    }
}
