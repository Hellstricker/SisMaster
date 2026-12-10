using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SisMaster.WebApps.WebApi.Data.Migrations
{
    /// <inheritdoc />
    public partial class ExcedenteRecebidoNoPagamento : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ExcedenteNota",
                table: "PagamentosInscricao",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "ExcedenteRecebido",
                table: "PagamentosInscricao",
                type: "decimal(10,2)",
                precision: 10,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<DateTime>(
                name: "ExcedenteResolvidoEm",
                table: "PagamentosInscricao",
                type: "datetime2",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ExcedenteNota",
                table: "PagamentosInscricao");

            migrationBuilder.DropColumn(
                name: "ExcedenteRecebido",
                table: "PagamentosInscricao");

            migrationBuilder.DropColumn(
                name: "ExcedenteResolvidoEm",
                table: "PagamentosInscricao");
        }
    }
}
