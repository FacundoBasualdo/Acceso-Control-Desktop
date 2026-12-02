using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ClubControlAcceso.Migrations;

/// <inheritdoc />
public partial class _20261201151542_InitialCreate : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "Configuracion",
            columns: table => new
            {
                Id = table.Column<int>(type: "INTEGER", nullable: false)
                    .Annotation("Sqlite:Autoincrement", true),
                NombreClub = table.Column<string>(type: "TEXT", nullable: false),
                RutaLogoClub = table.Column<string>(type: "TEXT", nullable: true),
                DiasAvisoVencimiento = table.Column<int>(type: "INTEGER", nullable: false),
                GoogleSheetId = table.Column<string>(type: "TEXT", nullable: true),
                RutaCredencialesGoogle = table.Column<string>(type: "TEXT", nullable: true),
                SincronizacionAutomaticaActiva = table.Column<bool>(type: "INTEGER", nullable: false),
                SegundosAperturaRele = table.Column<int>(type: "INTEGER", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Configuracion", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "PasesDia",
            columns: table => new
            {
                Id = table.Column<int>(type: "INTEGER", nullable: false)
                    .Annotation("Sqlite:Autoincrement", true),
                FechaHora = table.Column<DateTime>(type: "TEXT", nullable: false),
                FechaValidez = table.Column<DateTime>(type: "TEXT", nullable: false),
                Visitante = table.Column<string>(type: "TEXT", nullable: true),
                Dni = table.Column<string>(type: "TEXT", nullable: true),
                Genero = table.Column<string>(type: "TEXT", nullable: false),
                Monto = table.Column<decimal>(type: "TEXT", nullable: false),
                MetodoPago = table.Column<string>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PasesDia", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "Socios",
            columns: table => new
            {
                Id = table.Column<int>(type: "INTEGER", nullable: false)
                    .Annotation("Sqlite:Autoincrement", true),
                Nombre = table.Column<string>(type: "TEXT", nullable: false),
                Apellido = table.Column<string>(type: "TEXT", nullable: false),
                Dni = table.Column<string>(type: "TEXT", nullable: false),
                Email = table.Column<string>(type: "TEXT", nullable: true),
                Telefono = table.Column<string>(type: "TEXT", nullable: true),
                Genero = table.Column<string>(type: "TEXT", nullable: false),
                Categoria = table.Column<string>(type: "TEXT", nullable: false),
                Actividad = table.Column<string>(type: "TEXT", nullable: false),
                RutaFoto = table.Column<string>(type: "TEXT", nullable: true),
                CodigoRfid = table.Column<string>(type: "TEXT", nullable: true),
                Activo = table.Column<bool>(type: "INTEGER", nullable: false),
                Rol = table.Column<string>(type: "TEXT", nullable: false),
                FechaVencimientoCuota = table.Column<DateTime>(type: "TEXT", nullable: true),
                FechaAlta = table.Column<DateTime>(type: "TEXT", nullable: false),
                TutorId = table.Column<int>(type: "INTEGER", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Socios", x => x.Id);
                table.ForeignKey(
                    name: "FK_Socios_Socios_TutorId",
                    column: x => x.TutorId,
                    principalTable: "Socios",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "Ingresos",
            columns: table => new
            {
                Id = table.Column<int>(type: "INTEGER", nullable: false)
                    .Annotation("Sqlite:Autoincrement", true),
                SocioId = table.Column<int>(type: "INTEGER", nullable: true),
                NombrePersona = table.Column<string>(type: "TEXT", nullable: false),
                FechaHora = table.Column<DateTime>(type: "TEXT", nullable: false),
                TipoIngreso = table.Column<string>(type: "TEXT", nullable: false),
                Permitido = table.Column<bool>(type: "INTEGER", nullable: false),
                Motivo = table.Column<string>(type: "TEXT", nullable: false),
                SincronizadoSheets = table.Column<bool>(type: "INTEGER", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Ingresos", x => x.Id);
                table.ForeignKey(
                    name: "FK_Ingresos_Socios_SocioId",
                    column: x => x.SocioId,
                    principalTable: "Socios",
                    principalColumn: "Id");
            });

        migrationBuilder.CreateTable(
            name: "Pagos",
            columns: table => new
            {
                Id = table.Column<int>(type: "INTEGER", nullable: false)
                    .Annotation("Sqlite:Autoincrement", true),
                SocioId = table.Column<int>(type: "INTEGER", nullable: false),
                FechaPago = table.Column<DateTime>(type: "TEXT", nullable: false),
                NuevoVencimiento = table.Column<DateTime>(type: "TEXT", nullable: false),
                Monto = table.Column<decimal>(type: "TEXT", nullable: false),
                MetodoPago = table.Column<string>(type: "TEXT", nullable: false),
                Observaciones = table.Column<string>(type: "TEXT", nullable: true),
                SincronizadoSheets = table.Column<bool>(type: "INTEGER", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Pagos", x => x.Id);
                table.ForeignKey(
                    name: "FK_Pagos_Socios_SocioId",
                    column: x => x.SocioId,
                    principalTable: "Socios",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_Ingresos_SocioId",
            table: "Ingresos",
            column: "SocioId");

        migrationBuilder.CreateIndex(
            name: "IX_Pagos_SocioId",
            table: "Pagos",
            column: "SocioId");

        migrationBuilder.CreateIndex(
            name: "IX_Socios_CodigoRfid",
            table: "Socios",
            column: "CodigoRfid");

        migrationBuilder.CreateIndex(
            name: "IX_Socios_Dni",
            table: "Socios",
            column: "Dni",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Socios_TutorId",
            table: "Socios",
            column: "TutorId");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "Configuracion");

        migrationBuilder.DropTable(
            name: "Ingresos");

        migrationBuilder.DropTable(
            name: "Pagos");

        migrationBuilder.DropTable(
            name: "PasesDia");

        migrationBuilder.DropTable(
            name: "Socios");
    }
}
