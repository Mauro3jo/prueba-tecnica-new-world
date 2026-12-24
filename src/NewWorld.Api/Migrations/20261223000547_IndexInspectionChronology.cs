using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NewWorld.Api.Migrations
{
    /// <inheritdoc />
    public partial class IndexInspectionChronology : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "IX_Inspections_CreatedAt_Id",
                table: "Inspections",
                columns: new[] { "CreatedAt", "Id" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Inspections_CreatedAt_Id",
                table: "Inspections");
        }
    }
}
