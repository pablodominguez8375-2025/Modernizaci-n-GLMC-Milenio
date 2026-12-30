using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using PMGM.Api.Data;

#nullable disable
namespace PMGM.Api.Migrations;

/// <summary>Plantilla de los avisos internos de préstamo de la Biblioteca física.</summary>
[DbContext(typeof(NotificationDbContext))]
[Migration("20261230151000_AddPhysicalLoanNotification")]
public sealed class AddPhysicalLoanNotification : Migration
{
    protected override void Up(MigrationBuilder m)
    {
        m.Sql("""
            INSERT INTO core.notification_templates
                ("Id", "Code", "Version", "Name", "SubjectTemplate", "BodyTemplate",
                 "AllowedVariablesJson", "Sensitivity", "Status", "EffectiveFromUtc", "CreatedAtUtc")
            VALUES ('7d2b61f4-93ce-4f08-b1a5-2c6e8f40d917'::uuid,
                    'physical_library.loan', 1, 'Avisos de préstamo de la Biblioteca física',
                    'Biblioteca física: {{title}}',
                    '{{detail}}',
                    '["title","detail"]'::jsonb, 'internal', 'active',
                    '2026-12-30T00:00:00+00'::timestamptz,
                    '2026-12-30T00:00:00+00'::timestamptz)
            ON CONFLICT ("Code", "Version") DO NOTHING;
            """);
    }

    protected override void Down(MigrationBuilder m)
    {
        m.Sql("""
            DELETE FROM core.notification_templates
            WHERE "Id" = '7d2b61f4-93ce-4f08-b1a5-2c6e8f40d917'::uuid;
            """);
    }
}
