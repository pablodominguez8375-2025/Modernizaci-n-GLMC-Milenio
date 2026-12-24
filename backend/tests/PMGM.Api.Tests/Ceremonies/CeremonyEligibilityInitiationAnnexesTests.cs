using PMGM.Api.Modules.Ceremonies;
using Xunit;

namespace PMGM.Api.Tests.Ceremonies;

public sealed class CeremonyEligibilityInitiationAnnexesTests
{
    private static CeremonyEligibilityDecision Evaluate(IReadOnlyList<string>? missing, string type = CeremonyCodes.Type.Initiation)
        => CeremonyEligibilityPolicy.Evaluate(
            type, "approved", "approved", "approved", "approved",
            new CandidatePublicationEvidence(Guid.NewGuid(), CeremonyCodes.PublicationStatus.Published, 15, 15, "r"),
            candidateFinalBallotStatus: "approved",
            missingInitiationAnnexes: missing);

    [Fact]
    public void Faltan_anexos_deja_la_iniciacion_observada_y_nombra_lo_que_falta()
    {
        var decision = Evaluate(["Formulario de Solicitud de Ceremonias 2026"]);
        var req = Assert.Single(decision.Requirements, x => x.Code == CeremonyEligibilityPolicy.InitiationAnnexesRequirementCode);
        Assert.Equal(CeremonyCodes.ValidationStatus.Observed, req.Status);
        Assert.Contains("Formulario de Solicitud de Ceremonias 2026", req.Reason);
        Assert.False(decision.CanAuthorize);
    }

    [Fact]
    public void Con_todos_los_anexos_la_iniciacion_cumple()
    {
        var decision = Evaluate([]);
        Assert.Equal(CeremonyCodes.ValidationStatus.Approved,
            Assert.Single(decision.Requirements, x => x.Code == CeremonyEligibilityPolicy.InitiationAnnexesRequirementCode).Status);
    }

    [Fact]
    public void Sin_evaluar_anexos_o_en_otra_ceremonia_no_se_agrega_el_requisito()
    {
        Assert.DoesNotContain(Evaluate(null).Requirements, x => x.Code == CeremonyEligibilityPolicy.InitiationAnnexesRequirementCode);
        Assert.DoesNotContain(Evaluate(["x"], CeremonyCodes.Type.WageIncrease).Requirements,
            x => x.Code == CeremonyEligibilityPolicy.InitiationAnnexesRequirementCode);
    }
}
