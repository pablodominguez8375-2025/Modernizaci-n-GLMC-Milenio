using System.Security.Claims;
using PMGM.Api.Modules.Authorization;
using Xunit;

namespace PMGM.Api.Tests.Authorization;

/// <summary>
/// Perfil institucional «Administración de Museo»: administra el Museo y nada más.
/// Los perfiles de la Orden los asignan el Máster, Régimen Interior, la Gran Secretaría y la Gran Maestría.
/// </summary>
public sealed class MuseumAdministrationAuthorizationTests
{
    private readonly InstitutionalAccessService access = new();

    private static ClaimsPrincipal Identity(string role, bool order = true)
        => new(new ClaimsIdentity(
        [
            new Claim("sub", "museo"),
            new Claim(InstitutionalClaims.Role, role),
            new Claim(InstitutionalClaims.Scope, order ? "order" : "lodge")
        ], "test"));

    [Fact]
    public void Museum_profile_is_order_scoped_and_does_not_inherit_other_areas()
    {
        var museum = Identity(InstitutionalRoles.MuseumAdmin);

        Assert.True(access.CanManageMuseum(museum));
        Assert.False(access.CanManageMuseum(Identity(InstitutionalRoles.MuseumAdmin, order: false)));
        Assert.False(access.CanManageLibrary(museum, null));
        Assert.False(access.CanManageCommunications(museum));
        Assert.False(access.CanManageDocuments(museum, null));
        Assert.False(access.CanManageGrandArchive(museum));
        Assert.False(access.CanConfigureSystem(museum));
        Assert.False(access.CanEditOrderOffices(museum));

        Assert.False(access.CanManageMuseum(Identity(InstitutionalRoles.Librarian)));
        Assert.False(access.CanManageMuseum(Identity(InstitutionalRoles.Communications)));
    }

    [Fact]
    public void Museum_office_confers_the_museum_role_only_in_the_order()
    {
        Assert.Equal(InstitutionalRoles.MuseumAdmin, OfficeRoleConferral.RoleFor("administracion_museo", "grand_lodge"));
        Assert.Null(OfficeRoleConferral.RoleFor("administracion_museo", "workshop"));
    }

    [Fact]
    public void Order_offices_are_assigned_by_master_internal_affairs_grand_secretariat_and_grand_master()
    {
        Assert.True(access.CanEditOrderOffices(Identity(InstitutionalRoles.RegimenInterior)));
        Assert.True(access.CanEditOrderOffices(Identity(InstitutionalRoles.GranSecretaria)));
        Assert.True(access.CanEditOrderOffices(Identity(InstitutionalRoles.GranMaestria)));
        Assert.False(access.CanEditOrderOffices(Identity(InstitutionalRoles.GranOrador)));
        Assert.False(access.CanEditOrderOffices(Identity(InstitutionalRoles.GranTesoreria)));
    }
}
