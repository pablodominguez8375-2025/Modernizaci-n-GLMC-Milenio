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

    [Theory]
    [InlineData("/api/member-self")]
    [InlineData("/api/members")]
    [InlineData("/api/members/{memberId:guid}")]
    [InlineData("/api/gestion-logial/mi-ficha")]
    [InlineData("/api/institutional/organizations/{organizationId:guid}/profile")]
    [InlineData("/api/inventario/talleres/{organizationId:guid}/bienes")]
    [InlineData("/api/documentos")]
    [InlineData("/api/biblioteca/mis-planchas")]
    [InlineData("/api/calendar/sources")]
    [InlineData("/api/tesoreria/estado")]
    [InlineData("/api/gestion-logial/tesoreria/resumen")]
    [InlineData("/api/gestion-logial/hospitalaria")]
    [InlineData("/api/member-self/treasury")]
    [InlineData("/api/hospitalaria/aportes")]
    [InlineData("/api/session/me")]
    public void Member_screens_are_readable_in_view_as_with_masked_data(string route)
    {
        Assert.True(SupportViewAsAllowlist.Allows(route));
        Assert.True(SupportViewAsAllowlist.AllowsMasked(route));
    }

    [Theory]
    [InlineData("/api/members/export")]
    [InlineData("/api/privacy")]
    [InlineData("/api/members/{memberId:guid}/photo")]
    [InlineData("/api/documentos/{id:guid}/download")]
    [InlineData("/api/system/support/corrections")]
    public void Administration_privacy_and_downloads_stay_blocked_in_view_as(string route) => Assert.False(SupportViewAsAllowlist.Allows(route));

    [Fact]
    public void Masking_hides_rut_email_phone_and_address_at_any_depth_and_keeps_the_rest()
    {
        var node = System.Text.Json.Nodes.JsonNode.Parse("""
            {"displayName":"Hermano","rut":"11.111.111-1","degree":"master","person":{"email":"a@b.cl","phone":"+5691","homeAddress":"Calle 1","profession":"Arquitecto"},
             "items":[{"contactEmail":"x@y.cl","rutRevealSeconds":30,"birthDate":"1970-01-01","address":null}]}
            """);
        var text = SupportViewAsMasking.Mask(node)!.ToJsonString();
        Assert.DoesNotContain("11.111.111-1", text);
        Assert.DoesNotContain("a@b.cl", text);
        Assert.DoesNotContain("+5691", text);
        Assert.DoesNotContain("Calle 1", text);
        Assert.DoesNotContain("x@y.cl", text);
        Assert.Contains("\"degree\":\"master\"", text);
        Assert.Contains("\"profession\":\"Arquitecto\"", text);
        Assert.Contains("\"rutRevealSeconds\":30", text);
        Assert.Contains("\"address\":null", text);
    }
}
