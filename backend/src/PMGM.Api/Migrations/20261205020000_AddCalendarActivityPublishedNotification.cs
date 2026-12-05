using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using PMGM.Api.Data;

#nullable disable
namespace PMGM.Api.Migrations;

/// <summary>Plantilla del aviso interno "actividad publicada para su grado" (Obediencia o Taller).</summary>
[DbContext(typeof(NotificationDbContext))]
[Migration("20261205020000_AddCalendarActivityPublishedNotification")]
public sealed class AddCalendarActivityPublishedNotification : Migration
{
    protected override void Up(MigrationBuilder m)
    {
        m.Sql("""
            INSERT INTO core.notification_templates
                ("Id", "Code", "Version", "Name", "SubjectTemplate", "BodyTemplate",
                 "AllowedVariablesJson", "Sensitivity", "Status", "EffectiveFromUtc", "CreatedAtUtc")
            VALUES ('b7d2e4a1-6c35-4f08-9e17-3a5c8d210f64'::uuid,
                    'calendar.activity.published', 1, 'Actividad publicada para su grado',
                    'Nueva actividad: {{title}}',
                    'Se publicó la actividad «{{title}}» ({{when}}{{place}}). Puede agregarla a su calendario de Google, Outlook u otro.',
                    '["title","when","place"]'::jsonb, 'internal', 'active',
                    '2026-12-05T00:00:00+00'::timestamptz,
                    '2026-12-05T00:00:00+00'::timestamptz)
            ON CONFLICT ("Code", "Version") DO NOTHING;
            """);
    }

    protected override void Down(MigrationBuilder m)
    {
        m.Sql("""
            DELETE FROM core.notification_templates
            WHERE "Id" = 'b7d2e4a1-6c35-4f08-9e17-3a5c8d210f64'::uuid;
            """);
    }
}
