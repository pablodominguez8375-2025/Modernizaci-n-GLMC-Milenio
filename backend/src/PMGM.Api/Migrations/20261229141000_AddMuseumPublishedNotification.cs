using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using PMGM.Api.Data;

#nullable disable
namespace PMGM.Api.Migrations;

/// <summary>Plantilla del aviso interno «nuevo contenido en el Museo para su grado».</summary>
[DbContext(typeof(NotificationDbContext))]
[Migration("20261229141000_AddMuseumPublishedNotification")]
public sealed class AddMuseumPublishedNotification : Migration
{
    protected override void Up(MigrationBuilder m)
    {
        m.Sql("""
            INSERT INTO core.notification_templates
                ("Id", "Code", "Version", "Name", "SubjectTemplate", "BodyTemplate",
                 "AllowedVariablesJson", "Sensitivity", "Status", "EffectiveFromUtc", "CreatedAtUtc")
            VALUES ('c4e8a2d7-5b19-4d36-8a40-7f1d3b9e6c25'::uuid,
                    'museum.entry.published', 1, 'Nuevo contenido en el Museo para su grado',
                    'Museo de la Orden: {{title}}',
                    'Se publicó en el Museo de la Orden {{kind}}: «{{title}}». Puede verlo en el menú Museo.',
                    '["title","kind"]'::jsonb, 'internal', 'active',
                    '2026-12-29T00:00:00+00'::timestamptz,
                    '2026-12-29T00:00:00+00'::timestamptz)
            ON CONFLICT ("Code", "Version") DO NOTHING;
            """);
    }

    protected override void Down(MigrationBuilder m)
    {
        m.Sql("""
            DELETE FROM core.notification_templates
            WHERE "Id" = 'c4e8a2d7-5b19-4d36-8a40-7f1d3b9e6c25'::uuid;
            """);
    }
}
