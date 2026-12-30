using PMGM.Api.Modules.PhysicalLibrary;
using Xunit;

namespace PMGM.Api.Tests.PhysicalLibrary;

public sealed class PhysicalLoanRulesTests
{
    private static readonly DateOnly Today = new(2026, 12, 30);
    private static PhysicalBookLoan Loan(int dueInDays, int renewals = 0) => new() { Status = PhysicalLoanStatus.Active, LoanedOn = Today, DueOn = Today.AddDays(dueInDays), Renewals = renewals };

    [Fact]
    public void Initial_values_are_the_ones_the_sponsor_accepted()
    {
        var s = new PhysicalLoanSettings();
        Assert.Equal((30, 15, 1, 2, 3, 7, true), (s.LoanDays, s.RenewalDays, s.MaxRenewals, s.MaxLoans, s.NoticeDaysBefore, s.HoldDays, s.BlockWhenOverdue));
        Assert.Null(PhysicalLoanRules.Validate(new(30, 15, 1, 2, 3, 7, true)));
        Assert.Contains("préstamo", PhysicalLoanRules.Validate(new(0, 15, 1, 2, 3, 7, true)));
        Assert.Contains("cantidad", PhysicalLoanRules.Validate(new(30, 15, 1, 0, 3, 7, true)));
        Assert.Contains("retirar", PhysicalLoanRules.Validate(new(30, 15, 1, 2, 3, 31, true)));
    }

    [Theory]
    [InlineData("LIB-000014", 14)]
    [InlineData("lib 14", 14)]
    [InlineData("LIB'000014", 14)] // lector configurado con teclado en inglés: el guion llega como apóstrofo
    [InlineData(" 14 ", 14)]
    [InlineData("9780001234567", null)]
    [InlineData("LIB-", null)]
    [InlineData("0", null)]
    [InlineData(null, null)]
    public void The_book_number_can_be_scanned_or_typed(string? text, int? expected) => Assert.Equal(expected, PhysicalLoanRules.ParseLabel(text));

    [Fact]
    public void Renewal_respects_limit_waiting_list_and_overdue()
    {
        var s = new PhysicalLoanSettings();
        Assert.Null(PhysicalLoanRules.RenewalProblem(Loan(2), s, false, true, Today));
        Assert.Contains("renovaciones", PhysicalLoanRules.RenewalProblem(Loan(2, 1), s, false, true, Today));
        Assert.Contains("espera", PhysicalLoanRules.RenewalProblem(Loan(2), s, true, true, Today));
        Assert.Contains("atrasado", PhysicalLoanRules.RenewalProblem(Loan(-1), s, false, true, Today));
        Assert.Null(PhysicalLoanRules.RenewalProblem(Loan(-1), s, false, false, Today));
        Assert.Equal(Today.AddDays(17), PhysicalLoanRules.RenewedDue(Today.AddDays(2), Today, s));
        Assert.Equal(Today.AddDays(15), PhysicalLoanRules.RenewedDue(Today.AddDays(-5), Today, s));
    }

    [Theory]
    [InlineData(4, null)]
    [InlineData(3, "previo")]
    [InlineData(1, "previo")]
    [InlineData(0, "hoy")]
    [InlineData(-1, "atraso")]
    [InlineData(-6, "atraso")]
    [InlineData(-7, "atraso-7")]
    public void Each_due_date_has_one_notice_per_stage(int days, string? stage) => Assert.Equal(stage, PhysicalLoanRules.NoticeStage(Today.AddDays(days), Today, 3));
}
