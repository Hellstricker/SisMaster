using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SisMaster.WebApps.WebApi.Data.Migrations
{
    /// <inheritdoc />
    public partial class PlanoDePagamento : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "PlanoDiaVencimento",
                table: "Temporadas",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "PlanoNumeroParcelas",
                table: "Temporadas",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "PlanoPrimeiraParcela",
                table: "Temporadas",
                type: "date",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "PlanoDiaVencimento",
                table: "Temporadas");

            migrationBuilder.DropColumn(
                name: "PlanoNumeroParcelas",
                table: "Temporadas");

            migrationBuilder.DropColumn(
                name: "PlanoPrimeiraParcela",
                table: "Temporadas");
        }
    }
}
