using System.Security.Claims;
using PMGM.Api.Modules.Authorization;
using PMGM.Api.Modules.Bootstrap;
using Xunit;

namespace PMGM.Api.Tests.Integration;

public sealed class OrderOfficePolicyTests
{
    [Fact]
    public void Canonical_catalog_contains_order_offices_and_rejects_workshop_offices()
    {
        Assert.Equal("gran_tesorero", OfficeCodeCatalog.Canonicalize("grand_treasurer"));
        Assert.Contains(BootstrapCodes.OrderOffices, x => x.Code == "gran_hospitalario");
        Assert.DoesNotContain(BootstrapCodes.OrderOffices, x => x.Code == "secretary");
    }

    [Fact]
    public void Order_treasury_and_hospitalaria_confer_roles_but_workshop_code_does_not()
    {
        Assert.Equal(InstitutionalRoles.GranTesoreria, OfficeRoleConferral.RoleFor("gran_tesorero", BootstrapCodes.GrandLodgeType));
        Assert.Equal(InstitutionalRoles.GranHospitalaria, OfficeRoleConferral.RoleFor("gran_hospitalario", BootstrapCodes.GrandLodgeType));
        Assert.Null(OfficeRoleConferral.RoleFor("gran_tesorero", BootstrapCodes.WorkshopType));
    }
}
