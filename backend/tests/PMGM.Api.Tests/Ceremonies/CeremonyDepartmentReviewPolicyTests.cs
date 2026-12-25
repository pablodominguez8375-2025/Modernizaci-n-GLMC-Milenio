using PMGM.Api.Modules.Ceremonies;
using Xunit;

namespace PMGM.Api.Tests.Ceremonies;

public sealed class CeremonyDepartmentReviewPolicyTests
{
    private static CeremonyEligibilityDecision Evaluate(string? treasuryReview, string? hospitalariaReview)
        => CeremonyEligibilityPolicy.Evaluate(
            CeremonyCodes.Type.Affiliation, "approved", "approved", "approved", "approved", null,
            treasuryReviewStatus: treasuryReview, hospitalariaReviewStatus: hospitalariaReview);

    [Theory]
    [InlineData("validate", CeremonyCodes.ValidationStatus.Approved)]
    [InlineData("request_correction", CeremonyCodes.ValidationStatus.Observed)]
    [InlineData("reject", CeremonyCodes.ValidationStatus.Observed)]
    [InlineData(" VALIDATE ", CeremonyCodes.ValidationStatus.Approved)]
    public void La_decision_se_traduce_a_estado(string decision, string expected)
        => Assert.Equal(expected, CeremonyDepartmentReviewEndpoints.StatusFor(decision));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("aprobar")]
    public void Una_decision_desconocida_no_existe(string? decision)
        => Assert.Null(CeremonyDepartmentReviewEndpoints.StatusFor(decision));

    [Fact]
    public void Sin_decision_del_departamento_no_se_agrega_requisito()
    {
        var decision = Evaluate(null, null);
        Assert.DoesNotContain(decision.Requirements, x => x.Code is CeremonyCodes.ValidationType.TreasuryReview or CeremonyCodes.ValidationType.HospitalariaReview);
    }

    [Theory]
    [InlineData(CeremonyCodes.Type.Initiation)]
    [InlineData(CeremonyCodes.Type.Affiliation)]
    [InlineData(CeremonyCodes.Type.WageIncrease)]
    [InlineData(CeremonyCodes.Type.Exaltation)]
    [InlineData(CeremonyCodes.Type.Incorporation)]
    public void Con_validacion_obligatoria_sin_decision_la_ceremonia_queda_observada(string type)
    {
        var decision = CeremonyEligibilityPolicy.Evaluate(type, "approved", "approved", "approved", "approved", null, requireDepartmentReviews: true);
        foreach (var code in new[] { CeremonyCodes.ValidationType.TreasuryReview, CeremonyCodes.ValidationType.HospitalariaReview })
        {
            var requirement = Assert.Single(decision.Requirements, x => x.Code == code);
            Assert.Equal(CeremonyCodes.ValidationStatus.Observed, requirement.Status);
            Assert.Contains("Falta la validación", requirement.Reason);
        }
        Assert.False(decision.CanAuthorize);
    }

    [Fact]
    public void Con_validacion_obligatoria_y_ambas_validadas_el_requisito_queda_aprobado()
    {
        var decision = CeremonyEligibilityPolicy.Evaluate(CeremonyCodes.Type.Affiliation, "approved", "approved", "approved", "approved", null,
            treasuryReviewStatus: CeremonyCodes.ValidationStatus.Approved, hospitalariaReviewStatus: CeremonyCodes.ValidationStatus.Approved,
            requireDepartmentReviews: true);
        Assert.All(decision.Requirements.Where(x => x.Code is CeremonyCodes.ValidationType.TreasuryReview or CeremonyCodes.ValidationType.HospitalariaReview),
            x => Assert.Equal(CeremonyCodes.ValidationStatus.Approved, x.Status));
    }

    [Fact]
    public void Una_correccion_vigente_bloquea_y_una_validacion_nueva_la_levanta()
    {
        var blocked = Evaluate(CeremonyCodes.ValidationStatus.Observed, CeremonyCodes.ValidationStatus.Approved);
        Assert.False(blocked.CanAuthorize);
        Assert.Equal(CeremonyCodes.ValidationStatus.Observed,
            Assert.Single(blocked.Requirements, x => x.Code == CeremonyCodes.ValidationType.TreasuryReview).Status);
        var ok = Evaluate(CeremonyCodes.ValidationStatus.Approved, CeremonyCodes.ValidationStatus.Approved);
        Assert.Contains(ok.Requirements, x => x.Code == CeremonyCodes.ValidationType.HospitalariaReview &&
            x.Status == CeremonyCodes.ValidationStatus.Approved);
    }
}

public sealed class CeremonyDepartmentNoticesTests
{
    [Theory]
    [InlineData(CeremonyCodes.Type.Initiation, "Iniciación")]
    [InlineData(CeremonyCodes.Type.WageIncrease, "Aumento de Salario")]
    [InlineData(CeremonyCodes.Type.Exaltation, "Exaltación")]
    [InlineData(CeremonyCodes.Type.Affiliation, "Afiliación")]
    [InlineData(CeremonyCodes.Type.Incorporation, "Incorporación")]
    [InlineData("otra", "ceremonia")]
    public void La_etiqueta_de_la_ceremonia_es_legible(string type, string expected)
        => Assert.Equal(expected, CeremonyDepartmentNotices.CeremonyLabel(type));

    [Fact]
    public void Los_cuatro_revisores_reciben_aviso_por_su_cargo()
    {
        var offices = CeremonyDepartmentNotices.Reviewers.SelectMany(x => x.Offices).ToArray();
        Assert.Equivalent(new[] { "regimen_interior", "gran_tesorero", "gran_hospitalario", "gran_maestro" }, offices);
    }
}
