using System.Security.Claims;
using PMGM.Api.Modules.Authorization;
using PMGM.Api.Modules.DocumentManagement;
using PMGM.Api.Modules.DocumentManagement.Entities;
using Xunit;

namespace PMGM.Api.Tests.Authorization;

public sealed class LibraryMagazineMetadataAuthorizationTests
{
    private static InstitutionalDocument Document(
        string type = "revista",
        string classification = DocumentManagementCodes.Classification.Internal,
        string policy = DocumentManagementCodes.AccessPolicy.LibraryAuthenticated,
        bool workshop = false,
        bool activeCollection = true)
    {
        var organizationId = workshop ? Guid.NewGuid() : (Guid?)null;
        return new InstitutionalDocument
        {
            DocumentType = type,
            Classification = classification,
            AccessPolicy = policy,
            OrganizationId = organizationId,
            Collection = new DocumentCollection
            {
                Scope = workshop
                    ? DocumentManagementCodes.Scope.Organization
                    : DocumentManagementCodes.Scope.Order,
                OrganizationId = organizationId,
                Status = activeCollection
                    ? DocumentManagementCodes.CollectionStatus.Active
                    : DocumentManagementCodes.CollectionStatus.Retired
            }
        };
    }

    private static ClaimsPrincipal Identity(string role, string subject = "colaborador", bool order = true)
        => new(new ClaimsIdentity(
        [
            new Claim("sub", subject),
            new Claim(InstitutionalClaims.Role, role),
            new Claim(InstitutionalClaims.Scope, order ? "order" : "lodge")
        ], "test"));

    private static DynamicAccessCatalog MagazineGrant(
        string subject = "colaborador",
        bool active = true,
        int daysOffset = 0,
        string category = "magazine",
        string area = "library")
    {
        var catalog = DynamicAccessEndpoints.CreateCatalog();
        catalog.Profiles.Add(new DynamicProfile(
            Guid.NewGuid(), "colaborador-revista", "Colaborador Revista",
            "order", false, true, ["documents"],
            [new DynamicGrant(area, ["view", "edit"], [category])]));
        var today = DynamicAccessEndpoints.Today();
        catalog.Assignments.Add(new DynamicAssignment(
            Guid.NewGuid(), subject, "colaborador-revista", null,
            today.AddDays(daysOffset - 1),
            today.AddDays(daysOffset + 1), active));
        return catalog;
    }

    [Theory]
    [InlineData("magazine")]
    [InlineData("magazines")]
    [InlineData("revista")]
    [InlineData("revistas")]
    public void Grant_only_edits_internal_order_magazine(string type)
    {
        var grants = MagazineGrant();
        var access = new InstitutionalAccessService();
        var user = Identity("collaborator");
        var doc = Document(type);
        Assert.True(LibraryMagazineMetadataAuthorization.CanEditMetadata(user, access, grants, doc));
        Assert.False(DynamicAccessEndpoints.IsGranted(
            grants, "colaborador", "documentmanager", "edit", null, DynamicAccessEndpoints.Today()));
        Assert.False(LibraryMagazineMetadataAuthorization.CanEditMetadata(
            user, access, grants, Document("book")));
        Assert.False(LibraryMagazineMetadataAuthorization.CanEditMetadata(
            user, access, grants, Document(type, workshop: true)));
        Assert.False(LibraryMagazineMetadataAuthorization.CanEditMetadata(
            user, access, grants, Document(type, activeCollection: false)));
        Assert.False(LibraryMagazineMetadataAuthorization.CanEditMetadata(
            user, access, grants, Document(type, classification: DocumentManagementCodes.Classification.Confidential)));
        Assert.False(LibraryMagazineMetadataAuthorization.CanEditMetadata(
            user, access, grants, Document(type, policy: DocumentManagementCodes.AccessPolicy.ManagementOnly)));
    }

    [Fact]
    public void Revoked_expired_wrong_subject_category_or_area_denies_access()
    {
        var access = new InstitutionalAccessService();
        var user = Identity("collaborator");
        var doc = Document();
        Assert.False(LibraryMagazineMetadataAuthorization.CanEditMetadata(
            Identity("collaborator", "otro"), access, MagazineGrant(), doc));
        Assert.False(LibraryMagazineMetadataAuthorization.CanEditMetadata(
            user, access, MagazineGrant(active: false), doc));
        Assert.False(LibraryMagazineMetadataAuthorization.CanEditMetadata(
            user, access, MagazineGrant(daysOffset: -10), doc));
        Assert.False(LibraryMagazineMetadataAuthorization.CanEditMetadata(
            user, access, MagazineGrant(category: "book"), doc));
        Assert.False(LibraryMagazineMetadataAuthorization.CanEditMetadata(
            user, access, MagazineGrant(area: "documentmanager"), doc));
        Assert.False(LibraryMagazineMetadataAuthorization.CanEditMetadata(
            Identity("collaborator", order: false), access, MagazineGrant(), doc));
    }

    [Fact]
    public void Communications_may_edit_magazine_without_delegation_but_archivist_may_not()
    {
        var access = new InstitutionalAccessService();
        var grants = DynamicAccessEndpoints.CreateCatalog();
        var doc = Document();
        Assert.True(LibraryMagazineMetadataAuthorization.CanEditMetadata(
            Identity(InstitutionalRoles.Communications), access, grants, doc));
        Assert.False(LibraryMagazineMetadataAuthorization.CanEditMetadata(
            Identity(InstitutionalRoles.GrandArchivist), access, grants, doc));
        Assert.False(LibraryMagazineMetadataAuthorization.CanEditMetadata(
            Identity(InstitutionalRoles.DocumentManager), access, grants, doc));
        Assert.False(LibraryMagazineMetadataAuthorization.CanEditMetadata(
            Identity(InstitutionalRoles.Communications), access, grants, Document("book")));

        // Comunicaciones sometido a un perfil limitado sólo a lectura
        // no obtiene permiso de editar a través de la excepción de metadatos.
        grants.Profiles.Add(new DynamicProfile(
            Guid.NewGuid(), "bibliotecario-lectura", "Biblioteca lectura",
            "order", false, true, ["documents"],
            [new DynamicGrant("library", ["view"], ["magazine"])]));
        grants.Assignments.Add(new DynamicAssignment(
            Guid.NewGuid(), "colaborador", "bibliotecario-lectura", null,
            DynamicAccessEndpoints.Today().AddDays(-1), null, true));
        Assert.False(LibraryMagazineMetadataAuthorization.CanEditMetadata(
            Identity(InstitutionalRoles.Communications), access, grants, doc));
    }
    [Fact]
    public void Write_grant_stages_draft_magazine_but_cannot_stage_other_documents()
    {
        var access = new InstitutionalAccessService();
        var me = Identity("collaborator");
        var grant = MagazineGrant();
        grant.Profiles[^1] = grant.Profiles[^1] with
        {
            Grants = [new DynamicGrant("library", ["view", "write"], ["magazine"])]
        };
        Assert.True(LibraryMagazineMetadataAuthorization.CanStageMagazineContent(
            me, access, grant, Document()));
        Assert.False(LibraryMagazineMetadataAuthorization.CanCreateEditorialMagazine(
            me, access, grant)); // write no implica create
        Assert.False(LibraryMagazineMetadataAuthorization.CanEditMetadata(
            me, access, grant, Document())); // ni editar
        Assert.False(LibraryMagazineMetadataAuthorization.CanStageMagazineContent(
            Identity("collaborator", "otro"), access, grant, Document()));
        Assert.False(LibraryMagazineMetadataAuthorization.CanStageMagazineContent(
            me, access, MagazineGrant(), Document())); // solo edit
        Assert.False(LibraryMagazineMetadataAuthorization.CanStageMagazineContent(
            me, access, grant, Document("book")));
        Assert.False(LibraryMagazineMetadataAuthorization.CanStageMagazineContent(
            me, access, grant, Document(workshop: true)));
        Assert.False(LibraryMagazineMetadataAuthorization.CanStageMagazineContent(
            me, access, grant, Document(activeCollection: false)));
        Assert.False(LibraryMagazineMetadataAuthorization.CanStageMagazineContent(
            me, access, grant, Document(classification: DocumentManagementCodes.Classification.Confidential)));
        var published = Document();
        published.Status = DocumentManagementCodes.DocumentStatus.Published;
        Assert.False(LibraryMagazineMetadataAuthorization.CanStageMagazineContent(
            me, access, grant, published));
        var doc = Document();
        Assert.True(LibraryMagazineMetadataAuthorization.CanStageOwnMagazineVersion(
            me, access, grant, new DocumentVersion { Document = doc, CreatedBySubject = "colaborador" }));
        Assert.False(LibraryMagazineMetadataAuthorization.CanStageOwnMagazineVersion(
            me, access, grant, new DocumentVersion { Document = doc, CreatedBySubject = "otro" }));
        grant.Assignments[0] = grant.Assignments[0] with { IsActive = false };
        Assert.False(LibraryMagazineMetadataAuthorization.CanStageMagazineContent(
            me, access, grant, Document()));
    }

    [Fact]
    public void Magazine_publication_cannot_be_delegated_to_contributors()
    {
        var access = new InstitutionalAccessService();
        var document = Document();
        var catalog = MagazineGrant();
        Assert.False(LibraryMagazineMetadataAuthorization.CanPublishEditorialMagazine(
            Identity("collaborator"), access, catalog, document));
        Assert.False(LibraryMagazineMetadataAuthorization.CanPublishEditorialMagazine(
            Identity(InstitutionalRoles.GrandArchivist), access,
            DynamicAccessEndpoints.CreateCatalog(), document));
        Assert.False(LibraryMagazineMetadataAuthorization.CanPublishEditorialMagazine(
            Identity(InstitutionalRoles.DocumentManager), access,
            DynamicAccessEndpoints.CreateCatalog(), document));
        Assert.True(LibraryMagazineMetadataAuthorization.CanPublishEditorialMagazine(
            Identity(InstitutionalRoles.Communications), access,
            DynamicAccessEndpoints.CreateCatalog(), document));
        Assert.False(LibraryMagazineMetadataAuthorization.CanPublishEditorialMagazine(
            Identity(InstitutionalRoles.Communications, order: false), access,
            DynamicAccessEndpoints.CreateCatalog(), document));
        Assert.False(LibraryMagazineMetadataAuthorization.CanPublishEditorialMagazine(
            Identity(InstitutionalRoles.Communications), access,
            DynamicAccessEndpoints.CreateCatalog(), Document("book")));
        Assert.False(LibraryMagazineMetadataAuthorization.CanPublishEditorialMagazine(
            Identity(InstitutionalRoles.Communications), access,
            DynamicAccessEndpoints.CreateCatalog(), Document(activeCollection: false)));
        Assert.False(LibraryMagazineMetadataAuthorization.CanPublishEditorialMagazine(
            Identity(InstitutionalRoles.Communications), access,
            DynamicAccessEndpoints.CreateCatalog(), Document(workshop: true)));
        Assert.False(LibraryMagazineMetadataAuthorization.CanPublishEditorialMagazine(
            Identity(InstitutionalRoles.Communications), access,
            DynamicAccessEndpoints.CreateCatalog(),
            Document(classification: DocumentManagementCodes.Classification.Confidential)));
        document.Status = DocumentManagementCodes.DocumentStatus.Retired;
        Assert.False(LibraryMagazineMetadataAuthorization.CanPublishEditorialMagazine(
            Identity(InstitutionalRoles.Communications), access,
            DynamicAccessEndpoints.CreateCatalog(), document));

        // Comunicaciones con limitación técnica explícita de lectura
        // no obtiene permiso institucional de publicar por excepción.
        var viewOnly = MagazineGrant();
        viewOnly.Profiles[^1] = viewOnly.Profiles[^1] with
        {
            Grants = [new DynamicGrant("library", ["view"], ["magazine"])]
        };
        Assert.False(LibraryMagazineMetadataAuthorization.CanPublishEditorialMagazine(
            Identity(InstitutionalRoles.Communications), access, viewOnly, Document()));
    }

    [Fact]
    public void Create_draft_is_separate_from_edit_and_requires_live_category_grant()
    {
        var access = new InstitutionalAccessService();
        var person = Identity("collaborator");
        var createGrant = MagazineGrant();
        createGrant.Profiles[^1] = createGrant.Profiles[^1] with
        {
            Grants = [new DynamicGrant("library", ["view", "create"], ["magazine"])]
        };
        Assert.True(LibraryMagazineMetadataAuthorization.CanCreateEditorialMagazine(
            person, access, createGrant));
        Assert.False(LibraryMagazineMetadataAuthorization.CanEditMetadata(
            person, access, createGrant, Document()));
        Assert.False(LibraryMagazineMetadataAuthorization.CanCreateEditorialMagazine(
            person, access, MagazineGrant())); // solo view+edit
        Assert.False(LibraryMagazineMetadataAuthorization.CanCreateEditorialMagazine(
            Identity("collaborator", "otro"), access, createGrant));
        Assert.False(LibraryMagazineMetadataAuthorization.CanCreateEditorialMagazine(
            Identity("collaborator", order: false), access, createGrant));

        createGrant.Assignments[0] = createGrant.Assignments[0] with { IsActive = false };
        Assert.False(LibraryMagazineMetadataAuthorization.CanCreateEditorialMagazine(
            person, access, createGrant));
        Assert.True(LibraryMagazineMetadataAuthorization.CanCreateEditorialMagazine(
            Identity(InstitutionalRoles.Communications), access,
            DynamicAccessEndpoints.CreateCatalog()));
        Assert.False(LibraryMagazineMetadataAuthorization.CanCreateEditorialMagazine(
            Identity(InstitutionalRoles.GrandArchivist), access,
            DynamicAccessEndpoints.CreateCatalog()));
    }

    [Fact]
    public void Editorial_list_requires_live_magazine_edit_grant_not_just_general_read()
    {
        var access = new InstitutionalAccessService();
        var principal = Identity("collaborator");
        Assert.True(LibraryMagazineMetadataAuthorization.CanListEditableMagazines(
            principal, access, MagazineGrant()));
        Assert.False(LibraryMagazineMetadataAuthorization.CanListEditableMagazines(
            principal, access, MagazineGrant(active: false)));
        Assert.False(LibraryMagazineMetadataAuthorization.CanListEditableMagazines(
            principal, access, MagazineGrant(daysOffset: -10)));
        Assert.False(LibraryMagazineMetadataAuthorization.CanListEditableMagazines(
            Identity("collaborator", "distinto"), access, MagazineGrant()));
        Assert.False(LibraryMagazineMetadataAuthorization.CanListEditableMagazines(
            principal, access, MagazineGrant(category: "book")));
        Assert.False(LibraryMagazineMetadataAuthorization.CanListEditableMagazines(
            principal, access, MagazineGrant(area: "documentmanager")));
        Assert.False(LibraryMagazineMetadataAuthorization.CanListEditableMagazines(
            Identity("collaborator", order: false), access, MagazineGrant()));

        var viewOnly = MagazineGrant();
        viewOnly.Profiles[viewOnly.Profiles.Count - 1] = viewOnly.Profiles[^1] with
        {
            Grants = [new DynamicGrant("library", ["view"], ["magazine"])]
        };
        Assert.False(LibraryMagazineMetadataAuthorization.CanListEditableMagazines(
            principal, access, viewOnly));

        Assert.True(LibraryMagazineMetadataAuthorization.CanListEditableMagazines(
            Identity(InstitutionalRoles.Communications), access,
            DynamicAccessEndpoints.CreateCatalog()));
        Assert.False(LibraryMagazineMetadataAuthorization.CanListEditableMagazines(
            Identity(InstitutionalRoles.GrandArchivist), access,
            DynamicAccessEndpoints.CreateCatalog()));
        Assert.False(LibraryMagazineMetadataAuthorization.CanListEditableMagazines(
            Identity(InstitutionalRoles.DocumentManager), access,
            DynamicAccessEndpoints.CreateCatalog()));

        // Incluso con cargo de Comunicaciones, un perfil técnico de solo lectura
        // o de una categoría ajena no puede abrir el listado editable.
        Assert.False(LibraryMagazineMetadataAuthorization.CanListEditableMagazines(
            Identity(InstitutionalRoles.Communications), access, MagazineGrant(category: "book")));
    }

    /// <summary>Un Hermano sin cargo de la Orden, con Taller vigente, puede ser colaborador; sin Taller ni alcance de la Orden, no.</summary>
    [Fact]
    public void Collaborator_needs_a_current_workshop_or_order_scope()
    {
        var access = new InstitutionalAccessService();
        var brother = new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim("sub", "colaborador"), new Claim(InstitutionalClaims.Organization, Guid.NewGuid().ToString())], "test"));
        Assert.True(LibraryMagazineMetadataAuthorization.CanEditMetadata(brother, access, MagazineGrant(), Document()));
        Assert.False(LibraryMagazineMetadataAuthorization.CanEditMetadata(
            Identity("collaborator", order: false), access, MagazineGrant(), Document()));
        Assert.False(LibraryMagazineMetadataAuthorization.CanPublishEditorialMagazine(brother, access, MagazineGrant(), Document()));
    }

    /// <summary>El Bibliotecario administra sus bibliotecas; revista y boletín son de Comunicaciones (Sponsor, 31-12-2026).</summary>
    [Theory]
    [InlineData("magazine")]
    [InlineData("bulletin")]
    public void Librarian_does_not_manage_communications_publications(string type)
    {
        var access = new InstitutionalAccessService();
        var catalog = DynamicAccessEndpoints.CreateCatalog();
        var librarian = Identity(InstitutionalRoles.Librarian);
        Assert.False(LibraryMagazineMetadataAuthorization.CanEditMetadata(librarian, access, catalog, Document(type)));
        Assert.False(LibraryMagazineMetadataAuthorization.CanCreateEditorial(librarian, access, catalog, type));
        Assert.False(LibraryMagazineMetadataAuthorization.CanListEditable(librarian, access, catalog, type));
        Assert.False(LibraryMagazineMetadataAuthorization.CanStageMagazineContent(librarian, access, catalog, Document(type)));
        Assert.False(LibraryMagazineMetadataAuthorization.CanEditCover(librarian, access, catalog, Document(type)));
        Assert.True(LibraryMagazineMetadataAuthorization.CanEditCover(librarian, access, catalog, Document("book")));
    }

    /// <summary>Ser colaborador suma un permiso: no inscribe a la persona ni le cierra los demás menús.</summary>
    [Fact]
    public void Collaboration_adds_a_permission_without_restricting_the_rest()
    {
        var today = DynamicAccessEndpoints.Today();
        var catalog = DynamicAccessEndpoints.CreateCatalog();
        void Name(string code, string category)
        {
            catalog.Profiles.Add(new DynamicProfile(Guid.NewGuid(), code, "Colaborador", "order", false, true, ["documents"],
                [new DynamicGrant("library", ["view", "edit"], [category])]));
            catalog.Assignments.Add(new DynamicAssignment(Guid.NewGuid(), "hermano", code, null, today, null, true));
        }
        Name("collab-communications-1", "order_news");
        Name("collab-library-1", "magazine"); // delegación antigua de la Biblioteca: ya no vale
        Name("collab-library-2", "book");
        var effective = DynamicAccessEndpoints.WithSeparateCollaborations(catalog);
        Assert.True(DynamicViewAccess.Allows(effective, "hermano", "member", "view", null, today));
        Assert.True(DynamicViewAccess.Allows(effective, "hermano", "library", "search", null, today));
        bool Granted(string category) => DynamicAccessEndpoints.IsCategoryGranted(effective, "hermano", "library", "edit", category, null, today);
        Assert.True(Granted("order_news"));
        Assert.True(Granted("book"));
        Assert.False(Granted("magazine"));
        // Un perfil restrictivo de verdad sigue restringiendo.
        catalog.Profiles.Add(new DynamicProfile(Guid.NewGuid(), "solo-museo", "Solo Museo", "order", false, true, ["documents"], [new DynamicGrant("museum", ["view"])]));
        catalog.Assignments.Add(new DynamicAssignment(Guid.NewGuid(), "hermano", "solo-museo", null, today, null, true));
        Assert.False(DynamicViewAccess.Allows(DynamicAccessEndpoints.WithSeparateCollaborations(catalog), "hermano", "member", "view", null, today));
    }
}
