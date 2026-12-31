using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SisMaster.WebApps.WebApi.Data.Migrations
{
    /// <inheritdoc />
    public partial class LinkDePagamentoDaAnuidade : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "CobrancaOnlineId",
                table: "PagamentosDaAssociacao",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "AssociacaoDoPeriodoId",
                table: "CobrancasOnline",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_PagamentosDaAssociacao_CobrancaOnlineId",
                table: "PagamentosDaAssociacao",
                column: "CobrancaOnlineId");

            migrationBuilder.CreateIndex(
                name: "IX_CobrancasOnline_AssociacaoDoPeriodoId",
                table: "CobrancasOnline",
                column: "AssociacaoDoPeriodoId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_PagamentosDaAssociacao_CobrancaOnlineId",
                table: "PagamentosDaAssociacao");

            migrationBuilder.DropIndex(
                name: "IX_CobrancasOnline_AssociacaoDoPeriodoId",
                table: "CobrancasOnline");

            migrationBuilder.DropColumn(
                name: "CobrancaOnlineId",
                table: "PagamentosDaAssociacao");

            migrationBuilder.DropColumn(
                name: "AssociacaoDoPeriodoId",
                table: "CobrancasOnline");
        }
    }
}
