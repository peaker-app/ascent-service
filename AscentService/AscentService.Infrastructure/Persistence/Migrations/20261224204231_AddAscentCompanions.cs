using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AscentService.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddAscentCompanions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ascent_companions",
                columns: table => new
                {
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    ascent_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ascent_companions", x => new { x.ascent_id, x.user_id });
                    table.ForeignKey(
                        name: "FK_ascent_companions_ascents_ascent_id",
                        column: x => x.ascent_id,
                        principalTable: "ascents",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_ascent_companions_user",
                table: "ascent_companions",
                columns: new[] { "user_id", "ascent_id" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ascent_companions");
        }
    }
}
