using PMGM.Api.Modules.PhysicalLibrary;
using Xunit;

namespace PMGM.Api.Tests.PhysicalLibrary;

public sealed class PhysicalLibraryRulesTests
{
    private static readonly DateOnly Today = new(2026, 12, 30);

    [Theory]
    [InlineData(1, "LIB-000001")]
    [InlineData(1234567, "LIB-1234567")]
    public void The_label_is_the_fixed_visible_number(int number, string expected) => Assert.Equal(expected, PhysicalLibraryCodes.Label(number));

    [Fact]
    public void A_book_needs_title_author_and_degree()
    {
        var ok = new BookFields("Símbolos y valores", "Varios autores", 1);
        Assert.Null(PhysicalLibraryRules.ValidateBook(ok));
        Assert.Contains("título", PhysicalLibraryRules.ValidateBook(ok with { Title = " " }));
        Assert.Contains("autor", PhysicalLibraryRules.ValidateBook(ok with { Author = null }));
        Assert.Contains("grado", PhysicalLibraryRules.ValidateBook(ok with { MinimumDegree = 4 }));
        Assert.Contains("grado", PhysicalLibraryRules.ValidateBook(ok with { MinimumDegree = null }));
    }

    [Fact]
    public void Existing_books_carry_no_date_and_new_ones_require_it()
    {
        Assert.Null(PhysicalLibraryRules.ValidateAcquisition("initial", null, null, 1, Today));
        Assert.Contains("sin fecha", PhysicalLibraryRules.ValidateAcquisition("initial", Today, null, 1, Today));
        Assert.Contains("fecha", PhysicalLibraryRules.ValidateAcquisition("donation", null, null, 1, Today));
        Assert.Contains("fecha", PhysicalLibraryRules.ValidateAcquisition("purchase", Today.AddDays(1), null, 1, Today));
        Assert.Contains("cantidad", PhysicalLibraryRules.ValidateAcquisition("purchase", Today, null, 51, Today));
    }

    [Fact]
    public void A_withdrawal_needs_reason_date_and_note()
    {
        var ok = new WithdrawCopyRequest("damage", Today, "Dañado por humedad");
        Assert.Null(PhysicalLibraryRules.ValidateWithdrawal(ok, null, Today));
        Assert.Contains("motivo", PhysicalLibraryRules.ValidateWithdrawal(ok with { Kind = "x" }, null, Today));
        Assert.Contains("fecha", PhysicalLibraryRules.ValidateWithdrawal(ok with { On = Today.AddDays(1) }, null, Today));
        Assert.Contains("anterior", PhysicalLibraryRules.ValidateWithdrawal(ok with { On = Today.AddDays(-2) }, Today, Today));
        Assert.Contains("Explique", PhysicalLibraryRules.ValidateWithdrawal(ok with { Note = " " }, null, Today));
    }

    [Theory]
    [InlineData("Compañero", 2)]
    [InlineData("COMPANERO", 2)]
    [InlineData(" maestro ", 3)]
    [InlineData("1", 1)]
    [InlineData("otro", null)]
    public void The_sheet_accepts_degree_names_as_people_write_them(string text, int? expected) => Assert.Equal(expected, PhysicalLibraryRules.ParseDegree(text));

    [Fact]
    public void The_sheet_reads_chilean_dates_and_origins()
    {
        Assert.True(PhysicalLibraryRules.TryParseDate("3-12-2026", out var a)); Assert.Equal(new DateOnly(2026, 12, 3), a);
        Assert.True(PhysicalLibraryRules.TryParseDate("03/12/2026", out var b)); Assert.Equal(a, b);
        Assert.True(PhysicalLibraryRules.TryParseDate(" ", out var none)); Assert.Null(none);
        Assert.False(PhysicalLibraryRules.TryParseDate("diciembre", out _));
        Assert.Equal("donation", PhysicalLibraryRules.ParseOrigin("Donación"));
        Assert.Equal("initial", PhysicalLibraryRules.ParseOrigin(""));
        Assert.Null(PhysicalLibraryRules.ParseOrigin("regalo"));
    }

    [Fact]
    public void The_same_work_is_recognized_despite_case_and_spaces()
        => Assert.Equal(PhysicalLibraryRules.WorkKey("Símbolos  y Valores", "Varios"), PhysicalLibraryRules.WorkKey(" símbolos y valores ", "VARIOS"));
}
