using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using PMGM.Api.Data;

#nullable disable
namespace PMGM.Api.Migrations;

/// <summary>Plantilla del aviso interno «nueva novedad de Comunicaciones». Solo agrega una fila; las novedades usan las tablas existentes del Museo.</summary>
[DbContext(typeof(NotificationDbContext))]
[Migration("20261231130000_AddOrderNewsPublishedNotification")]
public sealed class AddOrderNewsPublishedNotification : Migration
{
    protected override void Up(MigrationBuilder m)
    {
        m.Sql("""
            INSERT INTO core.notification_templates
                ("Id", "Code", "Version", "Name", "SubjectTemplate", "BodyTemplate",
                 "AllowedVariablesJson", "Sensitivity", "Status", "EffectiveFromUtc", "CreatedAtUtc")
            VALUES ('7b1f0c52-93de-4a86-b0f4-2c6a58d1e937'::uuid,
                    'communications.news.published', 1, 'Nueva novedad de Comunicaciones',
                    'Novedades de la Orden: {{title}}',
                    'Comunicaciones publicó una novedad: «{{title}}».{{meeting}} Puede leerla en el menú Comunicaciones, categoría Novedades.',
                    '["title","meeting"]'::jsonb, 'internal', 'active',
                    '2026-12-31T00:00:00+00'::timestamptz,
                    '2026-12-31T00:00:00+00'::timestamptz)
            ON CONFLICT ("Code", "Version") DO NOTHING;
            """);
    }

    protected override void Down(MigrationBuilder m)
    {
        m.Sql("""
            DELETE FROM core.notification_templates
            WHERE "Id" = '7b1f0c52-93de-4a86-b0f4-2c6a58d1e937'::uuid;
            """);
    }
}
