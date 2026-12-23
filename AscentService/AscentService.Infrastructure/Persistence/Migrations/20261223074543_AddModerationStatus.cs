using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AscentService.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddModerationStatus : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "moderation_status",
                table: "ascents",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "Visible");

            migrationBuilder.AddColumn<string>(
                name: "moderation_status",
                table: "ascent_photos",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "Visible");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "moderation_status",
                table: "ascents");

            migrationBuilder.DropColumn(
                name: "moderation_status",
                table: "ascent_photos");
        }
    }
}
