using System.Security.Claims;
using PMGM.Api.Modules.Authorization;
using Xunit;

namespace PMGM.Api.Tests.Authorization;

public sealed class LodgeManagementAuthorizationTests
{
    private readonly InstitutionalAccessService access = new();

    [Fact]
    public void Workshop_secretariat_can_manage_only_with_organization_scope()
    {
        var organizationId = Guid.NewGuid();
        var principal = Principal(
            new Claim(InstitutionalClaims.Role, InstitutionalRoles.TallerSecretaria),
            new Claim(InstitutionalClaims.Organization, organizationId.ToString()));

        Assert.True(access.CanManageLodgeOperations(principal));
        Assert.True(access.CanManageOrganization(principal, organizationId));
        Assert.False(access.CanManageOrganization(principal, Guid.NewGuid()));
    }

    [Fact]
    public void RegimenInterior_does_not_inherit_lodge_minutes_or_attendance_access()
    {
        var principal = Principal(
            new Claim(InstitutionalClaims.Scope, "order"),
            new Claim(InstitutionalClaims.Role, InstitutionalRoles.RegimenInterior));

        Assert.False(access.CanManageLodgeOperations(principal));
        Assert.False(access.CanManageOrganization(principal, Guid.NewGuid()));
    }

    [Fact]
    public void Grand_lodge_admin_can_manage_lodge_operations()
    {
        var principal = Principal(
            new Claim(InstitutionalClaims.Scope, "order"),
            new Claim(InstitutionalClaims.Role, InstitutionalRoles.GranLogiaAdmin));

        Assert.True(access.CanManageLodgeOperations(principal));
    }

    [Theory]
    [InlineData(InstitutionalRoles.TallerVenerable)]
    [InlineData(InstitutionalRoles.TallerOrador)]
    [InlineData(InstitutionalRoles.TallerPrimerVigilante)]
    [InlineData(InstitutionalRoles.TallerSegundoVigilante)]
    [InlineData(InstitutionalRoles.TallerInmediatoExVenerable)]
    public void Lodge_officers_open_lodge_management_and_read_their_own_workshop_but_do_not_write(string role)
    {
        var organizationId = Guid.NewGuid();
        var principal = Principal(
            new Claim(InstitutionalClaims.Role, role),
            new Claim(InstitutionalClaims.Organization, organizationId.ToString()));

        Assert.True(access.CanViewLodgeManagement(principal));
        Assert.True(access.CanReadLodgeOperations(principal, organizationId));
        Assert.True(access.CanManageDocuments(principal, organizationId));
        Assert.False(access.CanReadLodgeOperations(principal, Guid.NewGuid()));
        Assert.False(access.CanManageOrganization(principal, organizationId));
        Assert.False(access.CanManageLodgeOperations(principal));
    }

    [Fact]
    public void A_plain_brother_or_a_treasurer_does_not_open_lodge_management()
    {
        var organizationId = Guid.NewGuid();
        var brother = Principal(new Claim(InstitutionalClaims.Organization, organizationId.ToString()));
        var treasurer = Principal(
            new Claim(InstitutionalClaims.Role, InstitutionalRoles.TallerTesoreria),
            new Claim(InstitutionalClaims.Organization, organizationId.ToString()));

        Assert.False(access.CanViewLodgeManagement(brother));
        Assert.False(access.CanReadLodgeOperations(brother, organizationId));
        Assert.False(access.CanViewLodgeManagement(treasurer));
        Assert.False(access.CanReadLodgeOperations(treasurer, organizationId));
    }

    [Theory]
    [InlineData(InstitutionalRoles.TallerVenerable)]
    [InlineData(InstitutionalRoles.TallerOrador)]
    [InlineData(InstitutionalRoles.TallerPrimerVigilante)]
    [InlineData(InstitutionalRoles.TallerSegundoVigilante)]
    [InlineData(InstitutionalRoles.TallerInmediatoExVenerable)]
    public void Lodge_officers_read_candidates_of_their_own_workshop_only(string role)
    {
        var organizationId = Guid.NewGuid();
        var principal = Principal(
            new Claim(InstitutionalClaims.Role, role),
            new Claim(InstitutionalClaims.Organization, organizationId.ToString()));

        Assert.True(access.CanReadLodgeCandidates(principal, organizationId));
        Assert.False(access.CanReadLodgeCandidates(principal, Guid.NewGuid()));
        Assert.False(access.CanManageOrganization(principal, organizationId));
    }

    [Fact]
    public void Order_roles_without_workshop_claim_do_not_read_lodge_candidates()
    {
        var principal = Principal(
            new Claim(InstitutionalClaims.Scope, "order"),
            new Claim(InstitutionalClaims.Role, InstitutionalRoles.GranOrador));

        Assert.False(access.CanReadLodgeCandidates(principal, Guid.NewGuid()));
    }

    private static ClaimsPrincipal Principal(params Claim[] claims)
        => new(new ClaimsIdentity(claims, "test"));
}
