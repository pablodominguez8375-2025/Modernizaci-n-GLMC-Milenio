using System.Security.Claims;
using PMGM.Api.Modules.Authorization;
using Xunit;

namespace PMGM.Api.Tests.Authorization;

public sealed class InstitutionalAccessServiceTests
{
    private readonly InstitutionalAccessService _service = new();

    [Fact]
    public void Master_edits_candidate_profiles_but_still_cannot_decide_on_them()
    {
        var organization = Guid.NewGuid();
        var master = CreateUser(new Claim(InstitutionalClaims.Scope, "order"), new Claim(InstitutionalClaims.Role, InstitutionalRoles.PlatformSuperAdmin));
        Assert.True(_service.CanEditCandidateProfile(master, organization));
        Assert.False(_service.CanManageOrganization(master, organization));
        Assert.False(_service.CanAuthorizeCeremonies(master));

        var stranger = CreateUser(new Claim(InstitutionalClaims.Role, InstitutionalRoles.TallerVenerable), new Claim(InstitutionalClaims.Organization, organization.ToString()));
        Assert.False(_service.CanEditCandidateProfile(stranger, organization));
        var secretary = CreateUser(new Claim(InstitutionalClaims.Role, InstitutionalRoles.TallerSecretaria), new Claim(InstitutionalClaims.Organization, organization.ToString()));
        Assert.True(_service.CanEditCandidateProfile(secretary, organization));
    }

    [Fact]
    public void MasterAdmin_CanConfigurePlatform_ButCannotPerformInstitutionalActs()
    {
        var organization = Guid.NewGuid();
        var user = CreateUser(
            new Claim(InstitutionalClaims.Scope, "order"),
            new Claim(InstitutionalClaims.Role, InstitutionalRoles.PlatformSuperAdmin),
            // An incorrectly provisioned Workshop claim must not grant a role.
            new Claim(InstitutionalClaims.Organization, organization.ToString()));

        Assert.True(_service.IsPlatformSuperAdmin(user));
        Assert.True(_service.HasRole(user, InstitutionalRoles.PlatformSuperAdmin));
        Assert.True(_service.CanConfigureSystem(user));

        Assert.False(_service.HasRole(user, InstitutionalRoles.GranLogiaAdmin));
        Assert.False(_service.HasRole(user, InstitutionalRoles.TallerVenerable));
        Assert.False(_service.CanReadOrganization(user, organization));
        Assert.False(_service.CanManageOrganization(user, organization));
        Assert.False(_service.CanManageWorkshopProfile(user, organization));
        Assert.False(_service.CanEditAnyWorkshopProfile(user));
        Assert.False(_service.CanManageLodgeOperations(user));
        Assert.False(_service.CanManageLodgeSecretariat(user, organization));
        Assert.False(_service.CanReadLodgeSecretariat(user, organization));
        Assert.False(_service.CanManageLodgeTreasury(user, organization));
        Assert.False(_service.CanManageLodgeHospitalaria(user, organization));
        Assert.False(_service.CanApproveLodgeExpenses(user, organization));
        Assert.False(_service.CanSignLodgeDocuments(user, organization));
        Assert.False(_service.CanManageLodgeInstruction(user, organization, 1));
        Assert.False(_service.CanParticipateInLodgeCouncil(user, organization));
        Assert.False(_service.CanManageLodgeCouncilSummaryAccess(user, organization));
        Assert.False(_service.CanApproveTransfers(user));
        Assert.False(_service.CanRunRegimenInteriorReports(user));
        Assert.False(_service.CanManageGrandSecretariat(user));
        Assert.False(_service.CanManageTreasuryRegularity(user));
        Assert.False(_service.CanManageHospitalariaRegularity(user));
        Assert.False(_service.CanManageGrandArchive(user));
        Assert.False(_service.CanEvaluateCeremonies(user));
        Assert.False(_service.CanProvideGrandMasterApproval(user));
        Assert.False(_service.CanAuthorizeCeremonies(user));
        Assert.False(_service.CanManageCandidatePublications(user, organization));
        Assert.False(_service.CanManageDocuments(user, organization));
        Assert.False(_service.CanManageLibrary(user, organization));
        Assert.False(_service.CanManageCommunications(user));
        Assert.False(_service.CanManagePrivacy(user));
    }

    [Fact]
    public void MasterAdmin_WithAccidentalInstitutionalRoleClaims_StillCannotApproveOrSign()
    {
        var workshop = Guid.NewGuid();
        var user = CreateUser(
            new Claim(InstitutionalClaims.Scope, "order"),
            new Claim(InstitutionalClaims.Role, InstitutionalRoles.PlatformSuperAdmin),
            new Claim(InstitutionalClaims.Role, InstitutionalRoles.GranLogiaAdmin),
            new Claim(InstitutionalClaims.Role, InstitutionalRoles.GranSecretaria),
            new Claim(InstitutionalClaims.Role, InstitutionalRoles.TallerVenerable),
            new Claim(InstitutionalClaims.Organization, workshop.ToString()));

        Assert.True(_service.CanConfigureSystem(user));
        Assert.False(_service.HasRole(user, InstitutionalRoles.GranLogiaAdmin));
        Assert.False(_service.CanApproveTransfers(user));
        Assert.False(_service.CanProvideGrandMasterApproval(user));
        Assert.False(_service.CanManageGrandSecretariat(user));
        Assert.False(_service.CanManageWorkshopProfile(user, workshop));
        Assert.False(_service.CanManageLodgeCouncilSummaryAccess(user, workshop));
        Assert.False(_service.CanSignLodgeDocuments(user, workshop));
    }

    [Fact]
    public void RealInstitutionalRoleKeepsItsAuthorizedOperationsAfterMasterIsolation()
    {
        var workshop = Guid.NewGuid();
        var grandSecretariat = CreateUser(
            new Claim(InstitutionalClaims.Scope, "order"),
            new Claim(InstitutionalClaims.Role, InstitutionalRoles.GranSecretaria));
        var venerable = CreateUser(
            new Claim(InstitutionalClaims.Role, InstitutionalRoles.TallerVenerable),
            new Claim(InstitutionalClaims.Organization, workshop.ToString()));

        Assert.True(_service.CanManageGrandSecretariat(grandSecretariat));
        Assert.False(_service.CanProvideGrandMasterApproval(grandSecretariat));
        Assert.True(_service.CanApproveLodgeExpenses(venerable, workshop));
        Assert.True(_service.CanSignLodgeDocuments(venerable, workshop));
        Assert.False(_service.CanApproveLodgeExpenses(venerable, Guid.NewGuid()));
    }

    [Fact]
    public void Venerable_approves_and_audits_Treasury_and_Hospitalaria_while_Orador_only_reads()
    {
        var workshop = Guid.NewGuid();
        var otherWorkshop = Guid.NewGuid();
        ClaimsPrincipal In(string role, Guid org) => CreateUser(
            new Claim(InstitutionalClaims.Role, role), new Claim(InstitutionalClaims.Organization, org.ToString()));
        var venerable = In(InstitutionalRoles.TallerVenerable, workshop);
        var orator = In(InstitutionalRoles.TallerOrador, workshop);

        // Venerable: aprueba gastos y aportes, y ve (sin escribir) Tesorería y Hospitalaria.
        Assert.True(_service.CanApproveLodgeExpenses(venerable, workshop));
        Assert.True(_service.CanReadLodgeTreasury(venerable, workshop));
        Assert.True(_service.CanReadLodgeHospitalaria(venerable, workshop));
        Assert.False(_service.CanManageLodgeTreasury(venerable, workshop));
        Assert.False(_service.CanManageLodgeHospitalaria(venerable, workshop));

        // Orador: solo vista de los mismos módulos, sin aprobar ni gestionar nada.
        Assert.True(_service.CanReadLodgeTreasury(orator, workshop));
        Assert.True(_service.CanReadLodgeHospitalaria(orator, workshop));
        Assert.False(_service.CanApproveLodgeExpenses(orator, workshop));
        Assert.False(_service.CanManageLodgeTreasury(orator, workshop));
        Assert.False(_service.CanManageLodgeHospitalaria(orator, workshop));

        // Solo en su propio Taller.
        Assert.False(_service.CanReadLodgeTreasury(venerable, otherWorkshop));
        Assert.False(_service.CanReadLodgeTreasury(orator, otherWorkshop));
        Assert.False(_service.CanReadLodgeHospitalaria(orator, otherWorkshop));

        // Otros cargos del Taller no ganan lectura de Tesorería por este cambio.
        foreach (var role in new[] { InstitutionalRoles.TallerSecretaria, InstitutionalRoles.TallerPrimerVigilante, InstitutionalRoles.TallerSegundoVigilante })
            Assert.False(_service.CanReadLodgeTreasury(In(role, workshop), workshop));

        // Quien gestiona Tesorería sigue leyéndola.
        Assert.True(_service.CanReadLodgeTreasury(In(InstitutionalRoles.TallerTesoreria, workshop), workshop));
    }

    [Fact]
    public void MalformedMasterWithoutOrderScope_CannotFallBackToLodgeOrGrandRoles()
    {
        var workshop = Guid.NewGuid();
        var user = CreateUser(
            new Claim(InstitutionalClaims.Role, InstitutionalRoles.PlatformSuperAdmin),
            new Claim(InstitutionalClaims.Role, InstitutionalRoles.GranLogiaAdmin),
            new Claim(InstitutionalClaims.Role, InstitutionalRoles.TallerVenerable),
            new Claim(InstitutionalClaims.Organization, workshop.ToString()));

        Assert.False(_service.IsPlatformSuperAdmin(user));
        Assert.False(_service.HasRole(user, InstitutionalRoles.PlatformSuperAdmin));
        Assert.False(_service.HasRole(user, InstitutionalRoles.GranLogiaAdmin));
        Assert.False(_service.CanConfigureSystem(user));
        Assert.False(_service.CanManageOrganization(user, workshop));
        Assert.False(_service.CanSignLodgeDocuments(user, workshop));
        Assert.False(_service.CanManageLodgeCouncilSummaryAccess(user, workshop));
    }

    [Fact]
    public void PlatformSuperAdmin_WithoutOrderScope_DoesNotBypassRoles()
    {
        var user = CreateUser(new Claim(InstitutionalClaims.Role, InstitutionalRoles.PlatformSuperAdmin));

        Assert.False(_service.IsPlatformSuperAdmin(user));
        Assert.False(_service.HasRole(user, InstitutionalRoles.GranLogiaAdmin));
    }

    [Fact]
    public void RegimenInterior_WithOrderScope_CanRunReports()
    {
        var user = CreateUser(
            new Claim(InstitutionalClaims.Scope, "order"),
            new Claim(InstitutionalClaims.Role, InstitutionalRoles.RegimenInterior));

        Assert.True(_service.CanRunRegimenInteriorReports(user));
    }

    [Fact]
    public void RegimenInterior_WithoutOrderScope_CannotRunReports()
    {
        var user = CreateUser(
            new Claim(InstitutionalClaims.Role, InstitutionalRoles.RegimenInterior));

        Assert.False(_service.CanRunRegimenInteriorReports(user));
    }

    [Fact]
    public void LodgeSecretariat_CanManageOwnOrganizationOnly()
    {
        var ownOrganization = Guid.NewGuid();
        var otherOrganization = Guid.NewGuid();
        var user = CreateUser(
            new Claim(InstitutionalClaims.Role, InstitutionalRoles.TallerSecretaria),
            new Claim(InstitutionalClaims.Organization, ownOrganization.ToString()));

        Assert.True(_service.CanManageOrganization(user, ownOrganization));
        Assert.False(_service.CanManageOrganization(user, otherOrganization));
    }

    [Theory]
    [InlineData(InstitutionalRoles.TallerSecretaria, false)]
    [InlineData(InstitutionalRoles.TallerVenerable, false)]
    [InlineData(InstitutionalRoles.GranSecretaria, true)]
    public void WorkshopProfileMetadata_IsEditableBySecretariatsAndTheVenerableWithinScope(string role, bool orderScoped)
    {
        var ownOrganization = Guid.NewGuid();
        var claims = new List<Claim> { new(InstitutionalClaims.Role, role) };
        if (orderScoped) claims.Add(new Claim(InstitutionalClaims.Scope, "order"));
        else claims.Add(new Claim(InstitutionalClaims.Organization, ownOrganization.ToString()));
        var user = CreateUser(claims.ToArray());

        Assert.True(_service.CanManageWorkshopProfile(user, ownOrganization));
        Assert.Equal(orderScoped, _service.CanManageWorkshopProfile(user, Guid.NewGuid()));
        Assert.True(_service.CanEditAnyWorkshopProfile(user));
    }

    [Theory]
    [InlineData(InstitutionalRoles.GranTesoreria, true)]
    [InlineData(InstitutionalRoles.TallerTesoreria, false)]
    [InlineData(InstitutionalRoles.TallerOrador, false)]
    [InlineData(InstitutionalRoles.GranLogiaAdmin, true)]
    [InlineData(InstitutionalRoles.PlatformSuperAdmin, true)]
    public void WorkshopProfileMetadata_IsNotEditableByTreasuryOrOtherWorkshopOfficers(string role, bool orderScoped)
    {
        var organizationId = Guid.NewGuid();
        var claims = new List<Claim> { new(InstitutionalClaims.Role, role) };
        if (orderScoped) claims.Add(new Claim(InstitutionalClaims.Scope, "order"));
        else claims.Add(new Claim(InstitutionalClaims.Organization, organizationId.ToString()));
        var user = CreateUser(claims.ToArray());

        Assert.False(_service.CanManageWorkshopProfile(user, organizationId));
        Assert.False(_service.CanEditAnyWorkshopProfile(user));
    }

    [Fact]
    public void Venerable_edits_only_the_profile_of_their_own_workshop()
    {
        var own = Guid.NewGuid();
        var user = CreateUser(new Claim(InstitutionalClaims.Role, InstitutionalRoles.TallerVenerable), new Claim(InstitutionalClaims.Organization, own.ToString()));
        Assert.True(_service.CanManageWorkshopProfile(user, own));
        Assert.False(_service.CanManageWorkshopProfile(user, Guid.NewGuid()));
        Assert.True(_service.CanEditAnyWorkshopProfile(user));
    }

    [Fact]
    public void RegimenInterior_with_order_scope_can_edit_any_workshop_profile_per_approved_demo()
    {
        var user = CreateUser(new Claim(InstitutionalClaims.Role, InstitutionalRoles.RegimenInterior), new Claim(InstitutionalClaims.Scope, "order"));
        Assert.True(_service.CanEditAnyWorkshopProfile(user));
    }

    [Fact]
    public void GrandSecretariat_without_order_scope_cannot_edit_workshop()
    {
        var organizationId = Guid.NewGuid();
        var user = CreateUser(new Claim(InstitutionalClaims.Role, InstitutionalRoles.GranSecretaria));
        Assert.False(_service.CanManageWorkshopProfile(user, organizationId));
        Assert.False(_service.CanEditAnyWorkshopProfile(user));
    }

    [Theory]
    [InlineData(InstitutionalRoles.TallerVenerable)]
    [InlineData(InstitutionalRoles.TallerInmediatoExVenerable)]
    [InlineData(InstitutionalRoles.TallerPrimerVigilante)]
    [InlineData(InstitutionalRoles.TallerSegundoVigilante)]
    [InlineData(InstitutionalRoles.TallerOrador)]
    [InlineData(InstitutionalRoles.TallerSecretaria)]
    [InlineData(InstitutionalRoles.TallerTesoreria)]
    [InlineData(InstitutionalRoles.TallerHospitalaria)]
    public void LodgeCouncilOfficers_CanReadSummaryOnlyWithinTheirWorkshop(string role)
    {
        var own = Guid.NewGuid();
        var user = CreateUser(new Claim(InstitutionalClaims.Role, role), new Claim(InstitutionalClaims.Organization, own.ToString()));

        Assert.True(_service.CanReadLodgeCouncilSummary(user, own));
        Assert.False(_service.CanReadLodgeCouncilSummary(user, Guid.NewGuid()));
        Assert.Equal(role == InstitutionalRoles.TallerVenerable, _service.CanManageLodgeCouncilSummaryAccess(user, own));
    }

    [Fact]
    public void LodgeAdminAlone_IsNeitherCouncilReaderNorSummaryDelegateManager()
    {
        var organization = Guid.NewGuid();
        var user = CreateUser(new Claim(InstitutionalClaims.Role, InstitutionalRoles.TallerAdmin), new Claim(InstitutionalClaims.Organization, organization.ToString()));

        Assert.False(_service.CanReadLodgeCouncilSummary(user, organization));
        Assert.False(_service.CanManageLodgeCouncilSummaryAccess(user, organization));
    }

    [Fact]
    public void PlatformAdministratorCannotDelegateCouncilSummaryAccessInPlaceOfVenerable()
    {
        var organization = Guid.NewGuid();
        var user = CreateUser(
            new Claim(InstitutionalClaims.Scope, "order"),
            new Claim(InstitutionalClaims.Role, InstitutionalRoles.PlatformSuperAdmin),
            new Claim(InstitutionalClaims.Organization, organization.ToString()));

        Assert.False(_service.CanManageLodgeCouncilSummaryAccess(user, organization));
    }

    [Fact]
    public void LodgeTreasurer_CanPrepareMonthlyStatementOnlyForOwnWorkshop()
    {
        var ownOrganization = Guid.NewGuid();
        var otherOrganization = Guid.NewGuid();
        var user = CreateUser(
            new Claim(InstitutionalClaims.Role, InstitutionalRoles.TallerTesoreria),
            new Claim(InstitutionalClaims.Organization, ownOrganization.ToString()));

        Assert.True(_service.CanPrepareTreasuryStatement(user, ownOrganization));
        Assert.False(_service.CanPrepareTreasuryStatement(user, otherOrganization));
        Assert.False(_service.CanManageTreasuryRegularity(user));
    }

    [Fact]
    public void GrandTreasurer_ReviewsButDoesNotPrepareWorkshopStatement()
    {
        var organization = Guid.NewGuid();
        var user = CreateUser(
            new Claim(InstitutionalClaims.Scope, "order"),
            new Claim(InstitutionalClaims.Role, InstitutionalRoles.GranTesoreria));

        Assert.True(_service.CanManageTreasuryRegularity(user));
        Assert.False(_service.CanPrepareTreasuryStatement(user, organization));
        Assert.False(_service.CanManageLodgeTreasury(user, organization));
    }

    [Fact]
    public void LodgeHospitalaria_CanManageAndReadOwnHospitalariaOnly()
    {
        var ownOrganization = Guid.NewGuid();
        var otherOrganization = Guid.NewGuid();
        var user = CreateUser(
            new Claim(InstitutionalClaims.Role, InstitutionalRoles.TallerHospitalaria),
            new Claim(InstitutionalClaims.Organization, ownOrganization.ToString()));

        Assert.True(_service.CanManageLodgeHospitalaria(user, ownOrganization));
        Assert.True(_service.CanReadLodgeHospitalaria(user, ownOrganization));
        Assert.False(_service.CanManageLodgeHospitalaria(user, otherOrganization));
        Assert.False(_service.CanReadLodgeHospitalaria(user, otherOrganization));
        Assert.False(_service.CanApproveLodgeExpenses(user, ownOrganization));
    }

    [Fact]
    public void LodgeVenerable_ReadsAndApprovesHospitalariaWithoutEditingIt()
    {
        var organization = Guid.NewGuid();
        var user = CreateUser(
            new Claim(InstitutionalClaims.Role, InstitutionalRoles.TallerVenerable),
            new Claim(InstitutionalClaims.Organization, organization.ToString()));

        Assert.True(_service.CanReadLodgeHospitalaria(user, organization));
        Assert.True(_service.CanApproveLodgeExpenses(user, organization));
        Assert.False(_service.CanManageLodgeHospitalaria(user, organization));
    }

    [Fact]
    public void LodgeSecretary_DoesNotManageOrReadHospitalaria()
    {
        var organization = Guid.NewGuid();
        var user = CreateUser(
            new Claim(InstitutionalClaims.Role, InstitutionalRoles.TallerSecretaria),
            new Claim(InstitutionalClaims.Organization, organization.ToString()));

        Assert.False(_service.CanManageLodgeHospitalaria(user, organization));
        Assert.False(_service.CanReadLodgeHospitalaria(user, organization));
        Assert.False(_service.CanApproveLodgeExpenses(user, organization));
    }

    [Fact]
    public void GrandHospitalaria_ManagesRegularityButCannotReadPrivateWorkshopAidLedger()
    {
        var organization = Guid.NewGuid();
        var user = CreateUser(
            new Claim(InstitutionalClaims.Scope, "order"),
            new Claim(InstitutionalClaims.Role, InstitutionalRoles.GranHospitalaria));

        Assert.True(_service.CanManageHospitalariaRegularity(user));
        Assert.False(_service.CanManageLodgeHospitalaria(user, organization));
        Assert.False(_service.CanReadLodgeHospitalaria(user, organization));
    }

    [Theory]
    [InlineData(InstitutionalRoles.TallerSegundoVigilante, 1, true)]
    [InlineData(InstitutionalRoles.TallerPrimerVigilante, 2, true)]
    [InlineData(InstitutionalRoles.TallerInmediatoExVenerable, 3, true)]
    [InlineData(InstitutionalRoles.TallerPrimerVigilante, 1, false)]
    [InlineData(InstitutionalRoles.TallerSegundoVigilante, 2, false)]
    [InlineData(InstitutionalRoles.TallerSecretaria, 3, false)]
    public void LodgeInstruction_UsesNormativeOfficerByDegree(string role, int degree, bool expected)
    {
        var organization = Guid.NewGuid();
        var user = CreateUser(
            new Claim(InstitutionalClaims.Role, role),
            new Claim(InstitutionalClaims.Organization, organization.ToString()));

        Assert.Equal(expected, _service.CanManageLodgeInstruction(user, organization, degree));
    }

    [Fact]
    public void LodgeInstruction_CannotCrossOrganizationBoundary()
    {
        var ownOrganization = Guid.NewGuid();
        var otherOrganization = Guid.NewGuid();
        var user = CreateUser(
            new Claim(InstitutionalClaims.Role, InstitutionalRoles.TallerSegundoVigilante),
            new Claim(InstitutionalClaims.Organization, ownOrganization.ToString()));

        Assert.False(_service.CanManageLodgeInstruction(user, otherOrganization, 1));
    }

    [Theory]
    [InlineData(InstitutionalRoles.TallerVenerable)]
    [InlineData(InstitutionalRoles.TallerInmediatoExVenerable)]
    [InlineData(InstitutionalRoles.TallerPrimerVigilante)]
    [InlineData(InstitutionalRoles.TallerSegundoVigilante)]
    [InlineData(InstitutionalRoles.TallerOrador)]
    [InlineData(InstitutionalRoles.TallerSecretaria)]
    [InlineData(InstitutionalRoles.TallerTesoreria)]
    [InlineData(InstitutionalRoles.TallerHospitalaria)]
    public void LodgeCouncil_RecognizesEightInstitutionalOffices(string role)
    {
        var organization = Guid.NewGuid();
        var user = CreateUser(
            new Claim(InstitutionalClaims.Role, role),
            new Claim(InstitutionalClaims.Organization, organization.ToString()));

        Assert.True(_service.CanParticipateInLodgeCouncil(user, organization));
    }

    [Fact]
    public void LodgeAdministratorSecurityProfile_IsNotAnInstitutionalCouncilOffice()
    {
        var organization = Guid.NewGuid();
        var user = CreateUser(
            new Claim(InstitutionalClaims.Role, InstitutionalRoles.TallerAdmin),
            new Claim(InstitutionalClaims.Organization, organization.ToString()));

        Assert.False(_service.CanParticipateInLodgeCouncil(user, organization));
    }

    [Fact]
    public void LodgeSecretariat_CannotApproveCandidatePublication()
    {
        var organization = Guid.NewGuid();
        var user = CreateUser(
            new Claim(InstitutionalClaims.Role, InstitutionalRoles.TallerSecretaria),
            new Claim(InstitutionalClaims.Organization, organization.ToString()));

        Assert.False(_service.CanManageCandidatePublications(user, organization));
    }

    [Fact]
    public void RegimenInterior_CannotApproveCandidatePublication()
    {
        var organization = Guid.NewGuid();
        var user = CreateUser(
            new Claim(InstitutionalClaims.Scope, "order"),
            new Claim(InstitutionalClaims.Role, InstitutionalRoles.RegimenInterior));

        Assert.False(_service.CanManageCandidatePublications(user, organization));
    }

    [Fact]
    public void GrandSecretariat_WithOrderScope_CanApproveCandidatePublication()
    {
        var organization = Guid.NewGuid();
        var user = CreateUser(
            new Claim(InstitutionalClaims.Scope, "order"),
            new Claim(InstitutionalClaims.Role, InstitutionalRoles.GranSecretaria));

        Assert.True(_service.CanManageCandidatePublications(user, organization));
    }

    [Fact]
    public void GrandSecretariat_WithoutOrderScope_CannotApproveCandidatePublication()
    {
        var organization = Guid.NewGuid();
        var user = CreateUser(new Claim(InstitutionalClaims.Role, InstitutionalRoles.GranSecretaria));

        Assert.False(_service.CanManageCandidatePublications(user, organization));
    }

    [Fact]
    public void GrandMaster_WithOrderScope_CanProvideGrandMasterApproval()
    {
        var user = CreateUser(
            new Claim(InstitutionalClaims.Scope, "order"),
            new Claim(InstitutionalClaims.Role, InstitutionalRoles.GranMaestria));

        Assert.True(_service.CanProvideGrandMasterApproval(user));
        Assert.True(_service.CanEvaluateCeremonies(user));
    }

    [Fact]
    public void GrandSecretariat_CannotProvideGrandMasterApproval()
    {
        var user = CreateUser(
            new Claim(InstitutionalClaims.Scope, "order"),
            new Claim(InstitutionalClaims.Role, InstitutionalRoles.GranSecretaria));

        Assert.False(_service.CanProvideGrandMasterApproval(user));
    }

    [Fact]
    public void GrandSecretariat_CannotApproveTransfers()
    {
        var user = CreateUser(
            new Claim(InstitutionalClaims.Scope, "order"),
            new Claim(InstitutionalClaims.Role, InstitutionalRoles.GranSecretaria));

        Assert.False(_service.CanApproveTransfers(user));
    }

    [Fact]
    public void GrandLodgeAdministrator_WithOrderScope_CanApproveTransfers()
    {
        var user = CreateUser(
            new Claim(InstitutionalClaims.Scope, "order"),
            new Claim(InstitutionalClaims.Role, InstitutionalRoles.GranLogiaAdmin));

        Assert.True(_service.CanApproveTransfers(user));
    }

    [Fact]
    public void Daily_secretariat_operations_remain_private_to_workshop_roles()
    {
        var organization = Guid.NewGuid();
        var other = Guid.NewGuid();
        var secretary = CreateUser(new Claim(InstitutionalClaims.Role, InstitutionalRoles.TallerSecretaria), new Claim(InstitutionalClaims.Organization, organization.ToString()));
        var venerable = CreateUser(new Claim(InstitutionalClaims.Role, InstitutionalRoles.TallerVenerable), new Claim(InstitutionalClaims.Organization, organization.ToString()));
        var internalAffairs = CreateUser(new Claim(InstitutionalClaims.Scope, "order"), new Claim(InstitutionalClaims.Role, InstitutionalRoles.RegimenInterior));
        var grandSecretariat = CreateUser(new Claim(InstitutionalClaims.Scope, "order"), new Claim(InstitutionalClaims.Role, InstitutionalRoles.GranSecretaria));

        Assert.True(_service.CanReadLodgeSecretariatOperations(secretary, organization));
        Assert.True(_service.CanReadLodgeSecretariatOperations(venerable, organization));
        Assert.False(_service.CanReadLodgeSecretariatOperations(secretary, other));
        Assert.False(_service.CanReadLodgeSecretariatOperations(internalAffairs, organization));
        Assert.False(_service.CanReadLodgeSecretariatOperations(grandSecretariat, organization));
        Assert.False(_service.CanManageLodgeSecretariat(grandSecretariat, organization));
    }

    [Fact]
    public void Inventario_del_Taller_lo_lleva_el_Maestro_de_Ceremonias_y_lo_consultan_los_demas_segun_la_decision()
    {
        var own = Guid.NewGuid();
        var other = Guid.NewGuid();
        ClaimsPrincipal Workshop(string role) => CreateUser(
            new Claim(InstitutionalClaims.Role, role), new Claim(InstitutionalClaims.Organization, own.ToString()));

        var master = Workshop(InstitutionalRoles.TallerMaestroCeremonias);
        Assert.True(_service.CanManageLodgeInventory(master, own));
        Assert.True(_service.CanReadLodgeInventory(master, own));
        Assert.False(_service.CanManageLodgeInventory(master, other));
        Assert.False(_service.CanReadLodgeInventory(master, other));

        foreach (var reader in new[] { InstitutionalRoles.TallerVenerable, InstitutionalRoles.TallerTesoreria, InstitutionalRoles.TallerOrador })
        {
            var user = Workshop(reader);
            Assert.True(_service.CanReadLodgeInventory(user, own));
            Assert.False(_service.CanManageLodgeInventory(user, own));
            Assert.False(_service.CanReadLodgeInventory(user, other));
        }

        // Los demás cargos del Taller no ven el Inventario.
        foreach (var denied in new[] { InstitutionalRoles.TallerSecretaria, InstitutionalRoles.TallerHospitalaria,
                     InstitutionalRoles.TallerPrimerVigilante, InstitutionalRoles.TallerSegundoVigilante, InstitutionalRoles.TallerInmediatoExVenerable })
        {
            var user = Workshop(denied);
            Assert.False(_service.CanReadLodgeInventory(user, own));
            Assert.False(_service.CanManageLodgeInventory(user, own));
        }

        // Gran Orador: consulta de todos los Talleres, sin escritura.
        var grandOrator = CreateUser(new Claim(InstitutionalClaims.Scope, "order"), new Claim(InstitutionalClaims.Role, InstitutionalRoles.GranOrador));
        Assert.True(_service.CanReadLodgeInventory(grandOrator, own));
        Assert.True(_service.CanReadLodgeInventory(grandOrator, other));
        Assert.False(_service.CanManageLodgeInventory(grandOrator, own));

        // Un rol de Taller con ámbito de otro Taller o sin Taller no concede nada; el Máster no actúa en lo institucional.
        var noWorkshop = CreateUser(new Claim(InstitutionalClaims.Role, InstitutionalRoles.TallerMaestroCeremonias));
        Assert.False(_service.CanReadLodgeInventory(noWorkshop, own));
        var platformMaster = CreateUser(new Claim(InstitutionalClaims.Scope, "order"), new Claim(InstitutionalClaims.Role, InstitutionalRoles.PlatformSuperAdmin));
        Assert.False(_service.CanReadLodgeInventory(platformMaster, own));
        Assert.False(_service.CanManageLodgeInventory(platformMaster, own));
    }

    private static ClaimsPrincipal CreateUser(params Claim[] claims)
        => new(new ClaimsIdentity(claims, authenticationType: "test"));
}
