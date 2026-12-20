using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SisMaster.WebApps.WebApi.Data.Migrations
{
    /// <inheritdoc />
    public partial class PlanoDeParcelasIndividual : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "PlanoDefinidoEm",
                table: "Inscricoes",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PlanoDefinidoPor",
                table: "Inscricoes",
                type: "nvarchar(150)",
                maxLength: 150,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "PlanoDiaVencimento",
                table: "Inscricoes",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PlanoMotivo",
                table: "Inscricoes",
                type: "nvarchar(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "PlanoNumeroParcelas",
                table: "Inscricoes",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "PlanoPrimeiraParcela",
                table: "Inscricoes",
                type: "date",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "PlanoDefinidoEm",
                table: "Inscricoes");

            migrationBuilder.DropColumn(
                name: "PlanoDefinidoPor",
                table: "Inscricoes");

            migrationBuilder.DropColumn(
                name: "PlanoDiaVencimento",
                table: "Inscricoes");

            migrationBuilder.DropColumn(
                name: "PlanoMotivo",
                table: "Inscricoes");

            migrationBuilder.DropColumn(
                name: "PlanoNumeroParcelas",
                table: "Inscricoes");

            migrationBuilder.DropColumn(
                name: "PlanoPrimeiraParcela",
                table: "Inscricoes");
        }
    }
}
