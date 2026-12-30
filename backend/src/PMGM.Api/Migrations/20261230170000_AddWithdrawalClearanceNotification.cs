using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using PMGM.Api.Data;

#nullable disable
namespace PMGM.Api.Migrations;

/// <summary>Plantilla del aviso previo a la carta de retiro voluntario (Tesorería, Hospitalaria y Biblioteca física).</summary>
[DbContext(typeof(NotificationDbContext))]
[Migration("20261230170000_AddWithdrawalClearanceNotification")]
public sealed class AddWithdrawalClearanceNotification : Migration
{
    protected override void Up(MigrationBuilder m)
    {
        m.Sql("""
            INSERT INTO core.notification_templates
                ("Id", "Code", "Version", "Name", "SubjectTemplate", "BodyTemplate",
                 "AllowedVariablesJson", "Sensitivity", "Status", "EffectiveFromUtc", "CreatedAtUtc")
            VALUES ('3c9e0a52-6b1d-4f7a-8e24-d5a1b7c93e08'::uuid,
                    'withdrawal.clearance_pending', 1, 'Hermano con pendientes antes de la carta de retiro',
                    'Carta de retiro: hay pendientes por revisar',
                    '{{detail}}',
                    '["detail"]'::jsonb, 'confidential', 'active',
                    '2026-12-30T00:00:00+00'::timestamptz,
                    '2026-12-30T00:00:00+00'::timestamptz)
            ON CONFLICT ("Code", "Version") DO NOTHING;
            """);
    }

    protected override void Down(MigrationBuilder m)
    {
        m.Sql("""
            DELETE FROM core.notification_templates
            WHERE "Id" = '3c9e0a52-6b1d-4f7a-8e24-d5a1b7c93e08'::uuid;
            """);
    }
}
