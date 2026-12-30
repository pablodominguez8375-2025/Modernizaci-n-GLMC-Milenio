using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using PMGM.Api.Data;

#nullable disable

namespace PMGM.Api.Migrations;

/// <summary>Delegaciones (nombre y ciudades) y su asignación a los Delegados Regionales. Agrega tablas y siembra las seis Delegaciones actuales sin ciudades; no toca datos existentes.</summary>
[DbContext(typeof(PmgmDbContext))]
[Migration("20261230200000_AddRegionalDelegations")]
public sealed class AddRegionalDelegations : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(name: "regional_delegations", schema: "core", columns: table => new
        {
            Id = table.Column<Guid>(type: "uuid", nullable: false),
            Name = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
            NameKey = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
            Status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
            CreatedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
            UpdatedBySubject = table.Column<string>(type: "character varying(320)", maxLength: 320, nullable: true)
        }, constraints: table => table.PrimaryKey("PK_regional_delegations", x => x.Id));
        migrationBuilder.CreateIndex(name: "UX_regional_delegations_name", schema: "core", table: "regional_delegations", column: "NameKey", unique: true);

        migrationBuilder.CreateTable(name: "regional_delegation_cities", schema: "core", columns: table => new
        {
            Id = table.Column<Guid>(type: "uuid", nullable: false),
            DelegationId = table.Column<Guid>(type: "uuid", nullable: false),
            City = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
            CityKey = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false)
        }, constraints: table =>
        {
            table.PrimaryKey("PK_regional_delegation_cities", x => x.Id);
            table.ForeignKey(name: "FK_regional_delegation_cities_delegations", column: x => x.DelegationId, principalSchema: "core", principalTable: "regional_delegations", principalColumn: "Id", onDelete: ReferentialAction.Cascade);
        });
        migrationBuilder.CreateIndex(name: "UX_regional_delegation_cities_city", schema: "core", table: "regional_delegation_cities", column: "CityKey", unique: true);

        migrationBuilder.CreateTable(name: "regional_delegate_delegations", schema: "core", columns: table => new
        {
            Id = table.Column<Guid>(type: "uuid", nullable: false),
            OfficeAssignmentId = table.Column<Guid>(type: "uuid", nullable: false),
            DelegationId = table.Column<Guid>(type: "uuid", nullable: false),
            AssignedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
            AssignedBySubject = table.Column<string>(type: "character varying(320)", maxLength: 320, nullable: true)
        }, constraints: table =>
        {
            table.PrimaryKey("PK_regional_delegate_delegations", x => x.Id);
            table.ForeignKey(name: "FK_regional_delegate_delegations_office_assignments", column: x => x.OfficeAssignmentId, principalSchema: "core", principalTable: "office_assignments", principalColumn: "Id", onDelete: ReferentialAction.Cascade);
            table.ForeignKey(name: "FK_regional_delegate_delegations_delegations", column: x => x.DelegationId, principalSchema: "core", principalTable: "regional_delegations", principalColumn: "Id", onDelete: ReferentialAction.Cascade);
        });
        migrationBuilder.CreateIndex(name: "UX_regional_delegate_delegations_pair", schema: "core", table: "regional_delegate_delegations", columns: new[] { "OfficeAssignmentId", "DelegationId" }, unique: true);

        // Las seis Delegaciones actuales de la Orden, sin ciudades: la Gran Secretaría las asigna desde la pantalla.
        migrationBuilder.Sql("""
            INSERT INTO core.regional_delegations ("Id", "Name", "NameKey", "Status", "CreatedAtUtc")
            VALUES (gen_random_uuid(), 'Valparaíso', 'valparaiso', 'active', now()),
                   (gen_random_uuid(), 'Ñuble y Bío Bío', 'nuble y bio bio', 'active', now()),
                   (gen_random_uuid(), 'Norte', 'norte', 'active', now()),
                   (gen_random_uuid(), 'Maule', 'maule', 'active', now()),
                   (gen_random_uuid(), 'Araucanía', 'araucania', 'active', now()),
                   (gen_random_uuid(), 'Perú', 'peru', 'active', now())
            ON CONFLICT DO NOTHING;
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(name: "regional_delegate_delegations", schema: "core");
        migrationBuilder.DropTable(name: "regional_delegation_cities", schema: "core");
        migrationBuilder.DropTable(name: "regional_delegations", schema: "core");
    }
}
