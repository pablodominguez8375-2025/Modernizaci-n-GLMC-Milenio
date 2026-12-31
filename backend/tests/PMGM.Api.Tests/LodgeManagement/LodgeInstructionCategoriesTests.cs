using PMGM.Api.Modules.LodgeManagement;
using Xunit;

namespace PMGM.Api.Tests.LodgeManagement;

public sealed class LodgeInstructionCategoriesTests
{
    [Fact]
    public void List_has_the_base_ones_and_those_used_by_the_workshop_without_repeating()
        => Assert.Equal([.. LodgeInstructionCategories.Base, "Astronomia", "Oratoria"], LodgeInstructionCategories.List([null, "Oratoria", "Astronomía", "FILOSOFIA Y MORAL", "Astronomia"]));

    [Theory]
    [InlineData(" filosofia y moral ", "Filosofía y Moral")]
    [InlineData("HISTORIA MASONICA", "Historia Masónica")]
    [InlineData("astronomía", "Astronomia")]
    [InlineData("  arte   real ", "Arte real")]
    [InlineData("   ", null)]
    [InlineData("123", null)]
    [InlineData(null, null)]
    public void Resolve_reuses_the_existing_name(string? text, string? expected) => Assert.Equal(expected, LodgeInstructionCategories.Resolve(text, ["Astronomia"]));

    [Fact]
    public void Resolve_rejects_long_names_and_keeps_the_enye()
    {
        Assert.Null(LodgeInstructionCategories.Resolve(new string('a', 81), []));
        Assert.Equal("Ano", LodgeInstructionCategories.Resolve("Ano", ["Año"]));
    }
}
