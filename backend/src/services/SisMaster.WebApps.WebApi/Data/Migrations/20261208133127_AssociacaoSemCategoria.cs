using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SisMaster.WebApps.WebApi.Data.Migrations
{
    /// <inheritdoc />
    public partial class AssociacaoSemCategoria : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "AssociacaoRecusadaEm",
                table: "Inscricoes",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "MotivoRecusaAssociacao",
                table: "Inscricoes",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "SoAssociacao",
                table: "Inscricoes",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "StatusAssociacao",
                table: "Inscricoes",
                type: "int",
                nullable: false,
                defaultValue: 0);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "AssociacaoRecusadaEm",
                table: "Inscricoes");

            migrationBuilder.DropColumn(
                name: "MotivoRecusaAssociacao",
                table: "Inscricoes");

            migrationBuilder.DropColumn(
                name: "SoAssociacao",
                table: "Inscricoes");

            migrationBuilder.DropColumn(
                name: "StatusAssociacao",
                table: "Inscricoes");
        }
    }
}
