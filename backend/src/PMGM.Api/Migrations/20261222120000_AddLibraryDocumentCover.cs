using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using PMGM.Api.Data;

#nullable disable

namespace PMGM.Api.Migrations;

/// <summary>
/// Portada personalizada de las publicaciones de la Biblioteca (todas las categorías): clave del objeto en el
/// almacén documental, tipo de imagen, huella y fecha. Todo nullable: sin portada se conserva el ícono de categoría.
/// </summary>
[DbContext(typeof(PmgmDbContext))]
[Migration("20261222120000_AddLibraryDocumentCover")]
public sealed class AddLibraryDocumentCover : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(name: "CoverObjectKey", schema: "core", table: "institutional_documents",
            type: "character varying(400)", maxLength: 400, nullable: true);
        migrationBuilder.AddColumn<string>(name: "CoverContentType", schema: "core", table: "institutional_documents",
            type: "character varying(40)", maxLength: 40, nullable: true);
        migrationBuilder.AddColumn<string>(name: "CoverSha256", schema: "core", table: "institutional_documents",
            type: "character varying(64)", maxLength: 64, nullable: true);
        migrationBuilder.AddColumn<DateTimeOffset>(name: "CoverUpdatedAtUtc", schema: "core", table: "institutional_documents",
            type: "timestamp with time zone", nullable: true);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        foreach (var column in new[] { "CoverObjectKey", "CoverContentType", "CoverSha256", "CoverUpdatedAtUtc" })
            migrationBuilder.DropColumn(name: column, schema: "core", table: "institutional_documents");
    }
}
