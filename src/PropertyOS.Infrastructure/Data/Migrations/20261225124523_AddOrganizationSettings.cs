using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PropertyOS.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddOrganizationSettings : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "organization_settings",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    OrganizationId = table.Column<Guid>(type: "uuid", nullable: false),
                    DefaultCurrency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false, defaultValue: "CAD"),
                    TimeZone = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false, defaultValue: "America/Toronto"),
                    DateFormat = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false, defaultValue: "YYYY-MM-DD"),
                    Language = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false, defaultValue: "en"),
                    InvoiceDueDays = table.Column<int>(type: "integer", nullable: false, defaultValue: 30),
                    InvoiceNumberPrefix = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false, defaultValue: "INV-"),
                    AutoGenerateMonthlyRent = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    AllowPartialPayments = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                    LateFeesEnabled = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    LateFeeGraceDays = table.Column<int>(type: "integer", nullable: false, defaultValue: 5),
                    LateFeeCalculationType = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false, defaultValue: "Flat"),
                    LateFeeFlatAmount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false, defaultValue: 50.00m),
                    LateFeePercentage = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false, defaultValue: 5.00m),
                    CompoundingLateFees = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    MaintenanceAutoAssign = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    NotifyTenantsOnMaintenanceStatusChange = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                    DefaultLeaseTermMonths = table.Column<int>(type: "integer", nullable: false, defaultValue: 12),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_organization_settings", x => x.Id);
                    table.CheckConstraint("CK_organization_settings_default_lease_term_months", "\"DefaultLeaseTermMonths\" > 0");
                    table.CheckConstraint("CK_organization_settings_invoice_due_days", "\"InvoiceDueDays\" > 0");
                    table.CheckConstraint("CK_organization_settings_late_fee_calculation_type", "\"LateFeeCalculationType\" IN ('Flat', 'Percentage')");
                    table.CheckConstraint("CK_organization_settings_late_fee_flat_amount", "\"LateFeeFlatAmount\" >= 0");
                    table.CheckConstraint("CK_organization_settings_late_fee_grace_days", "\"LateFeeGraceDays\" >= 0");
                    table.CheckConstraint("CK_organization_settings_late_fee_percentage", "\"LateFeePercentage\" >= 0 AND \"LateFeePercentage\" <= 100");
                    table.ForeignKey(
                        name: "FK_organization_settings_organizations_OrganizationId",
                        column: x => x.OrganizationId,
                        principalTable: "organizations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_organization_settings_OrganizationId",
                table: "organization_settings",
                column: "OrganizationId",
                unique: true);
            migrationBuilder.Sql(
                @"ALTER TABLE public.organization_settings ENABLE ROW LEVEL SECURITY;

CREATE POLICY org_isolation_select ON public.organization_settings
    FOR SELECT
    USING (""OrganizationId"" = (SELECT public.app_current_org_id()));

CREATE POLICY org_isolation_update ON public.organization_settings
    FOR UPDATE
    USING (""OrganizationId"" = (SELECT public.app_current_org_id()))
    WITH CHECK (""OrganizationId"" = (SELECT public.app_current_org_id()));

GRANT SELECT, UPDATE
    ON TABLE public.organization_settings
    TO propertyos_api;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "organization_settings");
        }
    }
}
