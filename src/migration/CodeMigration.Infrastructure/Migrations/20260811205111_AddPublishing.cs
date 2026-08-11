using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CodeMigration.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddPublishing : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ChangedFilesJson",
                table: "MigrationRun",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PrUrl",
                table: "MigrationRun",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ChangedFilesJson",
                table: "MigrationRun");

            migrationBuilder.DropColumn(
                name: "PrUrl",
                table: "MigrationRun");
        }
    }
}
