using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Quipu.Api.Datos.Migraciones
{
    /// <inheritdoc />
    public partial class LibroMayor : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // La verificación criptográfica del libro lee en aislamiento de instantánea.
            migrationBuilder.Sql("ALTER DATABASE CURRENT SET ALLOW_SNAPSHOT_ISOLATION ON", suppressTransaction: true);

            // Leer sin esperar a quien escribe. Azure SQL ya viene así: se activa para probar lo mismo que se publica.
            migrationBuilder.Sql("""
                IF (SELECT is_read_committed_snapshot_on FROM sys.databases WHERE database_id = DB_ID()) = 0
                    ALTER DATABASE CURRENT SET READ_COMMITTED_SNAPSHOT ON WITH ROLLBACK IMMEDIATE
                """, suppressTransaction: true);

            // EF no sabe crear tablas de libro mayor, por eso van en SQL. APPEND_ONLY hace que el motor
            // rechace UPDATE y DELETE, incluso del administrador.
            migrationBuilder.Sql("""
                CREATE TABLE Asientos (
                    Id bigint IDENTITY CONSTRAINT PK_Asientos PRIMARY KEY,
                    Tipo int NOT NULL,
                    Descripcion nvarchar(200) NOT NULL,
                    RegistradoEl datetimeoffset(3) NOT NULL
                ) WITH (LEDGER = ON (APPEND_ONLY = ON))
                """);

            migrationBuilder.CreateTable(
                name: "Cuentas",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Titular = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    Moneda = table.Column<string>(type: "nvarchar(3)", maxLength: 3, nullable: false),
                    Naturaleza = table.Column<int>(type: "int", nullable: false),
                    EsDeSistema = table.Column<bool>(type: "bit", nullable: false),
                    Saldo = table.Column<decimal>(type: "decimal(19,2)", precision: 19, scale: 2, nullable: false),
                    AbiertaEl = table.Column<DateTimeOffset>(type: "datetimeoffset(3)", precision: 3, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Cuentas", x => x.Id);
                    table.CheckConstraint("CK_Cuentas_Saldo", "EsDeSistema = 1 OR Saldo >= 0");
                });

            migrationBuilder.Sql("""
                CREATE TABLE Movimientos (
                    AsientoId bigint NOT NULL CONSTRAINT FK_Movimientos_Asientos_AsientoId REFERENCES Asientos,
                    CuentaId bigint NOT NULL CONSTRAINT FK_Movimientos_Cuentas_CuentaId REFERENCES Cuentas,
                    Debito decimal(19,2) NOT NULL,
                    Credito decimal(19,2) NOT NULL,
                    SaldoPosterior decimal(19,2) NOT NULL,
                    RegistradoEl datetimeoffset(3) NOT NULL,
                    CONSTRAINT PK_Movimientos PRIMARY KEY (AsientoId, CuentaId),
                    CONSTRAINT CK_Movimientos_UnLado
                        CHECK ((Debito > 0 AND Credito = 0) OR (Debito = 0 AND Credito > 0))
                ) WITH (LEDGER = ON (APPEND_ONLY = ON))
                """);

            // Las cajas son la contraparte de los depósitos. Naturaleza 1: deudora.
            migrationBuilder.Sql("""
                INSERT INTO Cuentas (Titular, Moneda, Naturaleza, EsDeSistema, Saldo, AbiertaEl) VALUES
                    (N'Caja en soles', 'PEN', 1, 1, 0, SYSDATETIMEOFFSET()),
                    (N'Caja en dólares', 'USD', 1, 1, 0, SYSDATETIMEOFFSET())
                """);

            migrationBuilder.CreateIndex(
                name: "IX_Movimientos_CuentaId",
                table: "Movimientos",
                column: "CuentaId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Movimientos");

            migrationBuilder.DropTable(
                name: "Asientos");

            migrationBuilder.DropTable(
                name: "Cuentas");
        }
    }
}
