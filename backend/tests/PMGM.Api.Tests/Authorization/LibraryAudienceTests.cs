using System.Security.Claims;
using PMGM.Api.Modules.Authorization;
using PMGM.Api.Modules.DocumentManagement;
using Xunit;

namespace PMGM.Api.Tests.Authorization;

/// <summary>Biblioteca Virtual: audiencia por cargo (los manuales de la plataforma se ven por cargo; 30-12-2026).</summary>
public sealed class LibraryAudienceTests
{
    private static readonly InstitutionalAccessService Access = new();

    private static ClaimsPrincipal Lodge(string role) => new(new ClaimsIdentity(
        [new Claim(InstitutionalClaims.Role, role), new Claim(InstitutionalClaims.Organization, Guid.NewGuid().ToString())], "test"));

    private static ClaimsPrincipal Order(string role) => new(new ClaimsIdentity(
        [new Claim(InstitutionalClaims.Role, role), new Claim(InstitutionalClaims.Scope, "order")], "test"));

    private static readonly string[] Treasury = [InstitutionalRoles.TallerTesoreria];

    [Fact]
    public void Sin_audiencia_la_ven_todos()
        => Assert.True(LibraryAudience.CanSee(Lodge(InstitutionalRoles.TallerOrador), Access, []));

    [Fact]
    public void Con_audiencia_solo_quien_tiene_ese_cargo()
    {
        Assert.True(LibraryAudience.CanSee(Lodge(InstitutionalRoles.TallerTesoreria), Access, Treasury));
        Assert.False(LibraryAudience.CanSee(Lodge(InstitutionalRoles.TallerSecretaria), Access, Treasury));
        Assert.False(LibraryAudience.CanSee(Lodge(InstitutionalRoles.TallerOrador), Access, Treasury));
        Assert.False(LibraryAudience.CanSee(Order(InstitutionalRoles.GranSecretaria), Access, Treasury));
    }

    [Fact]
    public void El_bibliotecario_ve_todo()
        => Assert.True(LibraryAudience.CanSee(Order(InstitutionalRoles.Librarian), Access, Treasury));

    [Fact]
    public void El_venerable_lee_los_cargos_del_taller_pero_no_los_de_la_orden()
    {
        Assert.True(LibraryAudience.CanSee(Lodge(InstitutionalRoles.TallerVenerable), Access, Treasury));
        Assert.False(LibraryAudience.CanSee(Lodge(InstitutionalRoles.TallerVenerable), Access, [InstitutionalRoles.GranTesoreria]));
    }

    [Fact]
    public void Un_hermano_sin_cargo_no_ve_los_manuales_de_cargo()
        => Assert.False(LibraryAudience.CanSee(new ClaimsPrincipal(new ClaimsIdentity([], "test")), Access, Treasury));

    [Fact]
    public void Quien_tiene_varios_cargos_ve_la_union()
    {
        var user = new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim(InstitutionalClaims.Role, InstitutionalRoles.TallerSecretaria), new Claim(InstitutionalClaims.Role, InstitutionalRoles.TallerTesoreria),
             new Claim(InstitutionalClaims.Organization, Guid.NewGuid().ToString())], "test"));
        Assert.True(LibraryAudience.CanSee(user, Access, Treasury));
        Assert.True(LibraryAudience.CanSee(user, Access, [InstitutionalRoles.TallerSecretaria]));
        Assert.False(LibraryAudience.CanSee(user, Access, [InstitutionalRoles.TallerHospitalaria]));
    }

    [Fact]
    public void La_subcategoria_hereda_la_audiencia_de_su_categoria()
    {
        var parent = new LibraryAudience.LibraryCategoryRow("manuales", null, "lodge_treasury");
        var child = new LibraryAudience.LibraryCategoryRow("m_hijo", "manuales", null);
        var own = new LibraryAudience.LibraryCategoryRow("m_propio", "manuales", "lodge_secretariat");
        var byCode = new[] { parent, child, own }.ToDictionary(x => x.Code);
        Assert.Equal(["lodge_treasury"], LibraryAudience.Effective(child, byCode));
        Assert.Equal(["lodge_secretariat"], LibraryAudience.Effective(own, byCode));
    }

    [Fact]
    public void Valida_y_normaliza_los_cargos_elegidos()
    {
        Assert.Equal((null, null), LibraryAudience.Validate(null));
        Assert.Equal((null, null), LibraryAudience.Validate([]));
        Assert.Equal(("lodge_secretariat,lodge_treasury", null), LibraryAudience.Validate([" LODGE_TREASURY ", "lodge_secretariat", "lodge_treasury"]));
        Assert.NotNull(LibraryAudience.Validate(["no_es_un_cargo"]).Error);
        Assert.NotNull(LibraryAudience.Validate([InstitutionalRoles.PlatformSuperAdmin]).Error);
    }
}
