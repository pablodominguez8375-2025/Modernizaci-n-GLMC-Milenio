using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using PMGM.Api.Data;

#nullable disable

namespace PMGM.Api.Migrations;

/// <summary>Documento firmado (PDF) de Gran Secretaría: p. ej. la Plancha de Autorización de Ceremonia. Todo nullable.</summary>
[DbContext(typeof(PmgmDbContext))]
[Migration("20261222230000_AddSecretariatDocumentSignedFile")]
public sealed class AddSecretariatDocumentSignedFile : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(name: "FileObjectKey", schema: "core", table: "secretariat_documents", type: "character varying(300)", maxLength: 300, nullable: true);
        migrationBuilder.AddColumn<string>(name: "FileName", schema: "core", table: "secretariat_documents", type: "character varying(255)", maxLength: 255, nullable: true);
        migrationBuilder.AddColumn<string>(name: "FileContentType", schema: "core", table: "secretariat_documents", type: "character varying(120)", maxLength: 120, nullable: true);
        migrationBuilder.AddColumn<long>(name: "FileSizeBytes", schema: "core", table: "secretariat_documents", type: "bigint", nullable: true);
        migrationBuilder.AddColumn<string>(name: "FileSha256", schema: "core", table: "secretariat_documents", type: "character varying(64)", maxLength: 64, nullable: true);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        foreach (var column in new[] { "FileObjectKey", "FileName", "FileContentType", "FileSizeBytes", "FileSha256" })
            migrationBuilder.DropColumn(name: column, schema: "core", table: "secretariat_documents");
    }
}
