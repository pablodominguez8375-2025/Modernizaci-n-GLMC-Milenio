using PMGM.Api.Modules.Ceremonies;
using PMGM.Api.Modules.Ceremonies.Entities;
using Xunit;

namespace PMGM.Api.Tests.Ceremonies;

public sealed class AdvancementDispensationDeclarationTests
{
    private static readonly DateOnly Today = new(2026, 12, 26);

    private static DispensationDeclaration Valid() => new("Cámara del Medio", "ACTA-1", new DateOnly(2026, 12, 1),
        [AdvancementRequirementCodes.MeetingAttendance], "Se dispensa la asistencia a tenidas a un 50 %");

    [Fact]
    public void Validate_AcceptsTheOfficialFormData() => Assert.Null(AdvancementDispensationDeclarations.Validate(Valid(), Today));

    [Theory]
    [InlineData("")]
    [InlineData("ab")]
    public void Validate_RequiresTheInstance(string instance)
        => Assert.NotNull(AdvancementDispensationDeclarations.Validate(Valid() with { Instance = instance }, Today));

    [Fact]
    public void Validate_RejectsFutureDateEmptyOrUnknownTypesAndShortText()
    {
        Assert.NotNull(AdvancementDispensationDeclarations.Validate(Valid() with { ApprovalDate = Today.AddDays(1) }, Today));
        Assert.NotNull(AdvancementDispensationDeclarations.Validate(Valid() with { Types = [] }, Today));
        Assert.NotNull(AdvancementDispensationDeclarations.Validate(Valid() with { Types = ["otro"] }, Today));
        Assert.NotNull(AdvancementDispensationDeclarations.Validate(Valid() with { RequirementAndReduction = "no" }, Today));
        Assert.NotNull(AdvancementDispensationDeclarations.Validate(Valid() with { ActaNumber = " " }, Today));
    }

    [Fact]
    public void IsPlain_OnlyForCasesWithoutMeetingAndMinute()
    {
        var plain = new AdvancementDispensationCase { Foundation = "texto", EligibleMasterIdsJson = "[]", ReductionsJson = "{}", Status = "council_approved", SubmittedBySubject = "x" };
        Assert.True(AdvancementDispensationDeclarations.IsPlain(plain));
        plain.MeetingId = Guid.NewGuid();
        Assert.False(AdvancementDispensationDeclarations.IsPlain(plain));
    }
}
