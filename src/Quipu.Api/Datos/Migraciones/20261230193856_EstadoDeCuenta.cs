using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Quipu.Api.Datos.Migraciones
{
    /// <inheritdoc />
    public partial class EstadoDeCuenta : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "IX_Movimientos_CuentaId_RegistradoEl_AsientoId",
                table: "Movimientos",
                columns: new[] { "CuentaId", "RegistradoEl", "AsientoId" })
                .Annotation("SqlServer:Include", new[] { "Debito", "Credito", "SaldoPosterior" });

            // Devuelve dos resultados: el saldo con el que empieza el periodo y sus movimientos.
            // El saldo inicial es el que dejó el último movimiento anterior: una lectura, no una suma.
            migrationBuilder.Sql("""
                CREATE PROCEDURE dbo.EstadoDeCuenta
                    @CuentaId bigint, @Desde datetimeoffset(3), @Hasta datetimeoffset(3)
                AS
                BEGIN
                    SET NOCOUNT ON;

                    SELECT TOP (1) SaldoPosterior
                    FROM dbo.Movimientos
                    WHERE CuentaId = @CuentaId AND RegistradoEl < @Desde
                    ORDER BY RegistradoEl DESC, AsientoId DESC;

                    SELECT m.AsientoId, m.RegistradoEl, a.Descripcion, m.Debito, m.Credito, m.SaldoPosterior
                    FROM dbo.Movimientos m
                    JOIN dbo.Asientos a ON a.Id = m.AsientoId
                    WHERE m.CuentaId = @CuentaId AND m.RegistradoEl >= @Desde AND m.RegistradoEl < @Hasta
                    ORDER BY m.RegistradoEl, m.AsientoId;
                END
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP PROCEDURE dbo.EstadoDeCuenta");

            migrationBuilder.DropIndex(
                name: "IX_Movimientos_CuentaId_RegistradoEl_AsientoId",
                table: "Movimientos");
        }
    }
}
