using PMGM.Api.Modules.Membership;
using Xunit;

namespace PMGM.Api.Tests;

public sealed class OfficeTermTests
{
    [Fact]
    public void Workshop_office_ends_two_years_after_start_by_default()
    {
        Assert.Equal(new DateOnly(2028, 12, 14), OfficeTerm.DefaultEnd(new DateOnly(2026, 12, 14)));
        Assert.Equal(new DateOnly(2026, 2, 28), OfficeTerm.DefaultEnd(new DateOnly(2024, 2, 29)));
        Assert.Null(OfficeTerm.DefaultEnd(null));
    }
}
