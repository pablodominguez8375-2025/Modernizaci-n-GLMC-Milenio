using PMGM.Api.Modules.Ceremonies;
using PMGM.Api.Modules.Treasury.Entities;
using Xunit;

namespace PMGM.Api.Tests.Ceremonies;

public sealed class GraduateDuesStandingTests
{
    private static CeremonyRequirementResult? Dues(string type, GraduateDuesStanding? standing) =>
        CeremonyEligibilityPolicy.Evaluate(type, "approved", "approved", "approved", "approved", null, graduateDues: standing)
            .Requirements.FirstOrDefault(x => x.Code == CeremonyCodes.ValidationType.GraduateTreasuryStanding);

    private static LodgeMemberCharge Charge(int year, int month, decimal amount, decimal paid)
    {
        var charge = new LodgeMemberCharge { Status = "pending", MemberAmount = amount, PeriodYear = year, PeriodMonth = month };
        if (paid > 0)
            charge.Payments.Add(new LodgeMemberPayment { Amount = paid, PaymentMethod = "cash", ReceiptNumber = "R-1", RecordedBySubject = "t" });
        return charge;
    }

    [Theory]
    [InlineData(CeremonyCodes.Type.WageIncrease)]
    [InlineData(CeremonyCodes.Type.Exaltation)]
    public void Sin_cuotas_vencidas_el_graduante_esta_a_plomo(string type)
        => Assert.Equal(CeremonyCodes.ValidationStatus.Approved, Dues(type, new GraduateDuesStanding(true, 0))!.Status);

    [Fact]
    public void Con_cuotas_vencidas_queda_observado_y_se_indica_la_cantidad()
    {
        var one = Dues(CeremonyCodes.Type.WageIncrease, new GraduateDuesStanding(true, 1))!;
        var three = Dues(CeremonyCodes.Type.Exaltation, new GraduateDuesStanding(true, 3))!;
        Assert.Equal(CeremonyCodes.ValidationStatus.Observed, one.Status);
        Assert.Contains("1 cuota mensual vencida", one.Reason);
        Assert.Equal(CeremonyCodes.ValidationStatus.Observed, three.Status);
        Assert.Contains("3 cuotas mensuales vencidas", three.Reason);
    }

    [Fact]
    public void Sin_graduante_identificado_no_se_puede_verificar()
        => Assert.Equal(CeremonyCodes.ValidationStatus.Observed, Dues(CeremonyCodes.Type.WageIncrease, new GraduateDuesStanding(false, 0))!.Status);

    [Fact]
    public void Con_cuotas_vencidas_la_solicitud_no_se_puede_autorizar()
    {
        var decision = CeremonyEligibilityPolicy.Evaluate(CeremonyCodes.Type.WageIncrease, "approved", "up_to_date", "up_to_date", "approved", null,
            graduateDues: new GraduateDuesStanding(true, 2));
        Assert.False(decision.CanAuthorize);
    }

    [Theory]
    [InlineData(CeremonyCodes.Type.Initiation)]
    [InlineData(CeremonyCodes.Type.Affiliation)]
    [InlineData(CeremonyCodes.Type.Incorporation)]
    public void Solo_aplica_a_aumento_y_exaltacion(string type)
        => Assert.Null(Dues(type, new GraduateDuesStanding(true, 5)));

    [Fact]
    public void Si_quien_llama_no_evalua_no_se_agrega_el_requisito()
        => Assert.Null(Dues(CeremonyCodes.Type.WageIncrease, null));

    [Fact]
    public void El_mes_en_curso_no_cuenta_como_vencido_y_el_pago_parcial_si()
    {
        var charges = new[]
        {
            Charge(2026, 9, 10000m, 10000m),  // pagada
            Charge(2026, 10, 10000m, 4000m),  // parcial: vencida
            Charge(2026, 11, 10000m, 0m),     // vencida
            Charge(2026, 12, 10000m, 0m)      // mes en curso: no cuenta
        };
        Assert.Equal(2, GraduateDuesStandingReader.CountOverduePeriods(charges, 202612));
        Assert.Equal(0, GraduateDuesStandingReader.CountOverduePeriods(new[] { Charge(2026, 12, 10000m, 0m) }, 202612));
    }
}
