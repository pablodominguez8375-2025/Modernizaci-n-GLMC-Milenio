using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using PMGM.Api.Data;

#nullable disable

namespace PMGM.Api.Migrations;

[DbContext(typeof(NotificationDbContext))]
[Migration("20261224190000_AddCeremonyDepartmentNotificationTemplates")]
public partial class AddCeremonyDepartmentNotificationTemplates : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            INSERT INTO core.notification_templates
                ("Id", "Code", "Version", "Name", "SubjectTemplate", "BodyTemplate",
                 "AllowedVariablesJson", "Sensitivity", "Status", "EffectiveFromUtc", "CreatedAtUtc")
            VALUES
                ('b5e0c1a4-6f1d-4a43-9b7e-3d2a5f8c0e11'::uuid,
                 'ceremony.department.review_requested',
                 1,
                 'Solicitud de ceremonia para su revisión',
                 'Solicitud de {{ceremonyType}} para su revisión',
                 'El Taller {{workshopName}} envió una solicitud de {{ceremonyType}}. Revísela en Ceremonias y registre su decisión como {{department}}.',
                 '["ceremonyType","workshopName","department"]'::jsonb,
                 'internal',
                 'active',
                 '2026-12-24T00:00:00+00'::timestamptz,
                 '2026-12-24T00:00:00+00'::timestamptz),
                ('c7a94d52-1b0e-4f6a-8d35-9e4b7a2c6f22'::uuid,
                 'ceremony.department.returned',
                 1,
                 'Solicitud de ceremonia devuelta al Taller',
                 '{{department}} devolvió la solicitud de {{ceremonyType}}',
                 '{{department}} devolvió al Taller {{workshopName}} la solicitud de {{ceremonyType}}. Motivo: {{reason}}. Corrija lo indicado y vuelva a enviarla.',
                 '["ceremonyType","workshopName","department","reason"]'::jsonb,
                 'internal',
                 'active',
                 '2026-12-24T00:00:00+00'::timestamptz,
                 '2026-12-24T00:00:00+00'::timestamptz)
            ON CONFLICT ("Code", "Version") DO NOTHING;
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            DELETE FROM core.notification_templates
            WHERE "Id" IN ('b5e0c1a4-6f1d-4a43-9b7e-3d2a5f8c0e11'::uuid, 'c7a94d52-1b0e-4f6a-8d35-9e4b7a2c6f22'::uuid);
            """);
    }
}
