using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AIHelpDesk.Api.Migrations
{
    /// <inheritdoc />
    public partial class AiJobFailureDetails : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Classification",
                table: "AiJobs");

            migrationBuilder.AddColumn<int>(
                name: "Category",
                table: "AiJobs",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "Confidence",
                table: "AiJobs",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "FailureReason",
                table: "AiJobs",
                type: "int",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Category",
                table: "AiJobs");

            migrationBuilder.DropColumn(
                name: "Confidence",
                table: "AiJobs");

            migrationBuilder.DropColumn(
                name: "FailureReason",
                table: "AiJobs");

            migrationBuilder.AddColumn<string>(
                name: "Classification",
                table: "AiJobs",
                type: "nvarchar(max)",
                nullable: true);
        }
    }
}
