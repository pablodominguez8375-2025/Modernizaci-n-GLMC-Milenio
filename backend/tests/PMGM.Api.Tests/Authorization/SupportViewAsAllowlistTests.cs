using PMGM.Api.Modules.Authorization;
using Xunit;

namespace PMGM.Api.Tests.Authorization;

public sealed class SupportViewAsAllowlistTests
{
    [Theory]
    [InlineData("/api/system/info")]
    [InlineData("/api/session/me")]
    public void Home_bootstrap_routes_are_readable_in_view_as(string route) => Assert.True(SupportViewAsAllowlist.Allows(route));

    [Theory]
    [InlineData("/api/system/user-accounts")]
    [InlineData("/api/system/access/catalog")]
    public void Administrative_routes_stay_blocked_in_view_as(string route) => Assert.False(SupportViewAsAllowlist.Allows(route));
}
