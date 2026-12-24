using PMGM.Api.Modules.Ceremonies;
using PMGM.Api.Modules.Ceremonies.Entities;
using PMGM.Api.Modules.GrandSecretariat;
using Xunit;

namespace PMGM.Api.Tests.GrandSecretariat;

public sealed class CeremonyProtocolPolicyTests
{
    [Fact]
    public void Chilean_santiago_lodge_requires_conditional_financial_and_hospitality_annexes()
    {
        var annexes = CeremonyProtocolPolicy.RequiredAnnexes("Chile", "santiago");

        Assert.Contains(annexes, x => x.Code == "fondo_defuncion_reposiciones" && x.Required);
        Assert.Contains(annexes, x => x.Code == "cuota_hospitalidad" && x.Required);
        Assert.Contains(annexes, x => x.Code == "decreto_1719_extranjero" && !x.Required);
    }

    [Fact]
    public void Non_chilean_oriente_does_not_require_chilean_only_annexes()
    {
        var annexes = CeremonyProtocolPolicy.RequiredAnnexes("Perú", "peru");

        Assert.False(annexes.Single(x => x.Code == "fondo_defuncion_reposiciones").Required);
        Assert.False(annexes.Single(x => x.Code == "cuota_hospitalidad").Required);
    }

    [Fact]
    public void Plancha_requires_grand_secretariat_annex_verification()
    {
        var latest = new Dictionary<string, CeremonyValidation>
        {
            [CeremonyCodes.ValidationType.InternalAffairs] = new() { ValidationType = CeremonyCodes.ValidationType.InternalAffairs, Status = CeremonyCodes.ValidationStatus.Approved },
            [CeremonyCodes.ValidationType.Treasury] = new() { ValidationType = CeremonyCodes.ValidationType.Treasury, Status = CeremonyCodes.ValidationStatus.Approved },
            [CeremonyCodes.ValidationType.Hospitalaria] = new() { ValidationType = CeremonyCodes.ValidationType.Hospitalaria, Status = CeremonyCodes.ValidationStatus.Approved },
            [CeremonyCodes.ValidationType.GrandMaster] = new() { ValidationType = CeremonyCodes.ValidationType.GrandMaster, Status = CeremonyCodes.ValidationStatus.Approved },
            [CeremonyProtocolPolicy.AnnexValidationType] = new() { ValidationType = CeremonyProtocolPolicy.AnnexValidationType, Status = CeremonyCodes.ValidationStatus.Pending }
        };

        Assert.False(CeremonyProtocolEndpoints.CanIssue(latest, true));
        latest[CeremonyProtocolPolicy.AnnexValidationType].Status = CeremonyCodes.ValidationStatus.Approved;
        Assert.True(CeremonyProtocolEndpoints.CanIssue(latest, true));
    }

    [Fact]
    public void Plancha_gate_applies_only_to_wage_increase_and_exaltation_but_admission_ceremonies_accept_annex_files()
    {
        Assert.True(CeremonyProtocolPolicy.Applies(CeremonyCodes.Type.WageIncrease));
        Assert.True(CeremonyProtocolPolicy.Applies(CeremonyCodes.Type.Exaltation));
        Assert.False(CeremonyProtocolPolicy.Applies(CeremonyCodes.Type.Initiation));
        Assert.True(CeremonyProtocolPolicy.AcceptsAnnexes(CeremonyCodes.Type.Initiation));
        Assert.True(CeremonyProtocolPolicy.AcceptsAnnexes(CeremonyCodes.Type.Affiliation));
        Assert.True(CeremonyProtocolPolicy.AcceptsAnnexes(CeremonyCodes.Type.Incorporation));
    }

    [Fact]
    public void Initiation_adds_request_form_and_defunction_fund_incorporation_annexes()
    {
        var chile = CeremonyProtocolPolicy.RequiredAnnexes("Chile", "santiago", CeremonyCodes.Type.Initiation);
        var wage = CeremonyProtocolPolicy.RequiredAnnexes("Chile", "santiago", CeremonyCodes.Type.WageIncrease);

        Assert.Contains(chile, x => x.Code == "formulario_solicitud_ceremonias" && x.Required);
        Assert.Contains(chile, x => x.Code == "fondo_defuncion_incorporacion" && !x.Required);
        Assert.DoesNotContain(wage, x => x.Code == "formulario_solicitud_ceremonias");
    }
}
