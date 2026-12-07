using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SisMaster.WebApps.WebApi.Data.Migrations
{
    /// <inheritdoc />
    public partial class IndicacaoDeInscrito : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "IndicacaoLimitePercentual",
                table: "Temporadas",
                type: "decimal(5,2)",
                precision: 5,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "IndicacaoPercentual",
                table: "Temporadas",
                type: "decimal(5,2)",
                precision: 5,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "IndicadoPorInscricaoId",
                table: "Inscricoes",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "IndicadoPorTexto",
                table: "Inscricoes",
                type: "nvarchar(150)",
                maxLength: 150,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "ValorDescontoIndicacao",
                table: "Inscricoes",
                type: "decimal(10,2)",
                precision: 10,
                scale: 2,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Inscricoes_IndicadoPorInscricaoId",
                table: "Inscricoes",
                column: "IndicadoPorInscricaoId");

            migrationBuilder.AddForeignKey(
                name: "FK_Inscricoes_Inscricoes_IndicadoPorInscricaoId",
                table: "Inscricoes",
                column: "IndicadoPorInscricaoId",
                principalTable: "Inscricoes",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Inscricoes_Inscricoes_IndicadoPorInscricaoId",
                table: "Inscricoes");

            migrationBuilder.DropIndex(
                name: "IX_Inscricoes_IndicadoPorInscricaoId",
                table: "Inscricoes");

            migrationBuilder.DropColumn(
                name: "IndicacaoLimitePercentual",
                table: "Temporadas");

            migrationBuilder.DropColumn(
                name: "IndicacaoPercentual",
                table: "Temporadas");

            migrationBuilder.DropColumn(
                name: "IndicadoPorInscricaoId",
                table: "Inscricoes");

            migrationBuilder.DropColumn(
                name: "IndicadoPorTexto",
                table: "Inscricoes");

            migrationBuilder.DropColumn(
                name: "ValorDescontoIndicacao",
                table: "Inscricoes");
        }
    }
}
