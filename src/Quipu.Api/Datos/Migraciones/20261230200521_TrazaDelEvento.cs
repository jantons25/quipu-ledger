using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Quipu.Api.Datos.Migraciones
{
    /// <inheritdoc />
    public partial class TrazaDelEvento : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Traza",
                table: "Eventos",
                type: "varchar(55)",
                unicode: false,
                maxLength: 55,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Traza",
                table: "Eventos");
        }
    }
}
