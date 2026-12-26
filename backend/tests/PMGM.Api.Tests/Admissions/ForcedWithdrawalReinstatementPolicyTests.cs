using PMGM.Api.Modules.Admissions;
using Xunit;

namespace PMGM.Api.Tests.Admissions;

public sealed class ForcedWithdrawalReinstatementPolicyTests
{
    private static readonly DateOnly Letter = new(2025, 6, 10);

    private static ForcedWithdrawalReinstatementInput Input(string cause, bool? dues = null, bool? chamber = null, bool? lodgeActive = null, bool grandMaster = false)
        => new(cause, Letter, dues, chamber, lodgeActive, grandMaster);

    [Fact]
    public void Absence_requires_one_full_year_since_the_letter()
    {
        var early = ForcedWithdrawalReinstatementPolicy.Evaluate(Input(ForcedWithdrawalCause.UnjustifiedAbsence), Letter.AddYears(1).AddDays(-1));
        Assert.False(early.Complies);
        Assert.Contains("2026-06-10", early.Reason);
        Assert.True(ForcedWithdrawalReinstatementPolicy.Evaluate(Input(ForcedWithdrawalCause.UnjustifiedAbsence), Letter.AddYears(1)).Complies);
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(false, false)]
    [InlineData(null, false)]
    public void Non_payment_requires_dues_paid(bool? paid, bool expected)
        => Assert.Equal(expected, ForcedWithdrawalReinstatementPolicy.Evaluate(Input(ForcedWithdrawalCause.NonPayment, dues: paid), Letter.AddDays(1)).Complies);

    [Theory]
    [InlineData(true, true)]
    [InlineData(false, false)]
    [InlineData(null, false)]
    public void Lack_of_masonic_spirit_requires_favorable_chamber_resolution(bool? favorable, bool expected)
        => Assert.Equal(expected, ForcedWithdrawalReinstatementPolicy.Evaluate(Input(ForcedWithdrawalCause.LackOfMasonicSpirit, chamber: favorable), Letter.AddDays(1)).Complies);

    [Fact]
    public void Grand_master_authorization_needs_two_years_and_an_inactive_issuing_lodge()
    {
        var input = Input(ForcedWithdrawalCause.LackOfMasonicSpirit, lodgeActive: false, grandMaster: true);
        Assert.False(ForcedWithdrawalReinstatementPolicy.Evaluate(input, Letter.AddYears(2).AddDays(-1)).Complies);
        Assert.True(ForcedWithdrawalReinstatementPolicy.Evaluate(input, Letter.AddYears(2)).Complies);
        Assert.False(ForcedWithdrawalReinstatementPolicy.Evaluate(Input(ForcedWithdrawalCause.NonPayment, lodgeActive: true, grandMaster: true), Letter.AddYears(3)).Complies);
        Assert.False(ForcedWithdrawalReinstatementPolicy.Evaluate(Input(ForcedWithdrawalCause.NonPayment, lodgeActive: null, grandMaster: true), Letter.AddYears(3)).Complies);
    }

    [Fact]
    public void Future_letter_date_and_unknown_cause_do_not_comply()
    {
        Assert.False(ForcedWithdrawalReinstatementPolicy.Evaluate(Input(ForcedWithdrawalCause.NonPayment, dues: true), Letter.AddDays(-1)).Complies);
        Assert.False(ForcedWithdrawalReinstatementPolicy.Evaluate(Input("otra"), Letter.AddYears(5)).Complies);
        Assert.False(ForcedWithdrawalCause.IsValid("otra"));
    }
}
