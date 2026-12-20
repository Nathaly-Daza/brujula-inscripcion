using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Brujula.Api.Migrations;

/// <inheritdoc />
public partial class _20261220214731_InitialCreate : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "Contacto",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                Nombre = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                Correo = table.Column<string>(type: "nvarchar(254)", maxLength: 254, nullable: false),
                CorreoNormalizado = table.Column<string>(type: "nvarchar(254)", maxLength: 254, nullable: false),
                Celular = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: true),
                Ciudad = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                CreadoUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Contacto", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "Autorizacion",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                ContactoId = table.Column<int>(type: "int", nullable: false),
                Canal = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                Tipo = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                VersionPolitica = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                Campana = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                Origen = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                FechaUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Autorizacion", x => x.Id);
                table.ForeignKey(
                    name: "FK_Autorizacion_Contacto_ContactoId",
                    column: x => x.ContactoId,
                    principalTable: "Contacto",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "IX_Autorizacion_Contacto_Canal_Fecha",
            table: "Autorizacion",
            columns: new[] { "ContactoId", "Canal", "FechaUtc" });

        migrationBuilder.CreateIndex(
            name: "IX_Contacto_Ciudad",
            table: "Contacto",
            column: "Ciudad");

        migrationBuilder.CreateIndex(
            name: "UX_Contacto_CorreoNormalizado",
            table: "Contacto",
            column: "CorreoNormalizado",
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "Autorizacion");

        migrationBuilder.DropTable(
            name: "Contacto");
    }
}
