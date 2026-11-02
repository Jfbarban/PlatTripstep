using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ClubResenas.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class PerfilAsesorEnriquecido : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Especialidad",
                table: "PerfilesAsesor",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "InstagramUrl",
                table: "PerfilesAsesor",
                type: "nvarchar(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TelegramUrl",
                table: "PerfilesAsesor",
                type: "nvarchar(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "XUrl",
                table: "PerfilesAsesor",
                type: "nvarchar(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "YouTubeUrl",
                table: "PerfilesAsesor",
                type: "nvarchar(300)",
                maxLength: 300,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Especialidad",
                table: "PerfilesAsesor");

            migrationBuilder.DropColumn(
                name: "InstagramUrl",
                table: "PerfilesAsesor");

            migrationBuilder.DropColumn(
                name: "TelegramUrl",
                table: "PerfilesAsesor");

            migrationBuilder.DropColumn(
                name: "XUrl",
                table: "PerfilesAsesor");

            migrationBuilder.DropColumn(
                name: "YouTubeUrl",
                table: "PerfilesAsesor");
        }
    }
}
