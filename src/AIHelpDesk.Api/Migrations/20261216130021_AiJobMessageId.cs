using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AIHelpDesk.Api.Migrations
{
    /// <inheritdoc />
    public partial class AiJobMessageId : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "MessageId",
                table: "AiJobs",
                type: "nvarchar(max)",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "MessageId",
                table: "AiJobs");
        }
    }
}
