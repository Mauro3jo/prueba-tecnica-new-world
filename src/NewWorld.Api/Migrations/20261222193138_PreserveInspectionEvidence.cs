using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NewWorld.Api.Migrations
{
    /// <inheritdoc />
    public partial class PreserveInspectionEvidence : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "DecodeProfile",
                table: "Inspections",
                type: "character varying(40)",
                maxLength: 40,
                nullable: false,
                defaultValue: "unspecified");

            migrationBuilder.AddColumn<string>(
                name: "DocumentCountry",
                table: "Inspections",
                type: "character varying(100)",
                maxLength: 100,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "DocumentManufacturer",
                table: "Inspections",
                type: "character varying(160)",
                maxLength: 160,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<int>(
                name: "DocumentYear",
                table: "Inspections",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "NonApplicabilityBasis",
                table: "Inspections",
                type: "character varying(300)",
                maxLength: 300,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "VinReportJson",
                table: "Inspections",
                type: "jsonb",
                nullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "CK_Inspection_DocumentYear",
                table: "Inspections",
                sql: "\"DocumentYear\" IS NULL OR \"DocumentYear\" BETWEEN 1000 AND 9999");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Inspection_DocumentYear",
                table: "Inspections");

            migrationBuilder.DropColumn(
                name: "DecodeProfile",
                table: "Inspections");

            migrationBuilder.DropColumn(
                name: "DocumentCountry",
                table: "Inspections");

            migrationBuilder.DropColumn(
                name: "DocumentManufacturer",
                table: "Inspections");

            migrationBuilder.DropColumn(
                name: "DocumentYear",
                table: "Inspections");

            migrationBuilder.DropColumn(
                name: "NonApplicabilityBasis",
                table: "Inspections");

            migrationBuilder.DropColumn(
                name: "VinReportJson",
                table: "Inspections");
        }
    }
}
