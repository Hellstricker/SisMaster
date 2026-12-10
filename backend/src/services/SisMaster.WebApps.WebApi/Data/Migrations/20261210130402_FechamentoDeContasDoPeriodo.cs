using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SisMaster.WebApps.WebApi.Data.Migrations
{
    /// <inheritdoc />
    public partial class FechamentoDeContasDoPeriodo : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "ContasFechadasEm",
                table: "PeriodosDaAssociacao",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ContasFechadasPor",
                table: "PeriodosDaAssociacao",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ContasFechadasEm",
                table: "PeriodosDaAssociacao");

            migrationBuilder.DropColumn(
                name: "ContasFechadasPor",
                table: "PeriodosDaAssociacao");
        }
    }
}
