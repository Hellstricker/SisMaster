using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SisMaster.WebApps.WebApi.Data.Migrations
{
    /// <inheritdoc />
    public partial class PeriodosDaAssociacao : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "PeriodoId",
                table: "Temporadas",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "PeriodosDaAssociacao",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AssociacaoId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Nome = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    Inicio = table.Column<DateOnly>(type: "date", nullable: false),
                    Fim = table.Column<DateOnly>(type: "date", nullable: false),
                    Anuidade = table.Column<decimal>(type: "decimal(10,2)", precision: 10, scale: 2, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PeriodosDaAssociacao", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PeriodosDaAssociacao_Associacoes_AssociacaoId",
                        column: x => x.AssociacaoId,
                        principalTable: "Associacoes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Temporadas_PeriodoId",
                table: "Temporadas",
                column: "PeriodoId");

            migrationBuilder.CreateIndex(
                name: "IX_PeriodosDaAssociacao_AssociacaoId_Inicio",
                table: "PeriodosDaAssociacao",
                columns: new[] { "AssociacaoId", "Inicio" });

            migrationBuilder.AddForeignKey(
                name: "FK_Temporadas_PeriodosDaAssociacao_PeriodoId",
                table: "Temporadas",
                column: "PeriodoId",
                principalTable: "PeriodosDaAssociacao",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            // Dados existentes: um período por associação e ano (1º de janeiro a 31 de dezembro, anuidade de R$ 300,00) e cada temporada passa a apontar para o do seu ano.
            migrationBuilder.Sql(@"
SELECT NEWID() AS Id, c.AssociacaoId, t.Ano INTO #P
FROM Temporadas t JOIN Campeonatos c ON c.Id = t.CampeonatoId
GROUP BY c.AssociacaoId, t.Ano;

INSERT INTO PeriodosDaAssociacao (Id, AssociacaoId, Nome, Inicio, Fim, Anuidade)
SELECT Id, AssociacaoId, CAST(Ano AS nvarchar(50)), DATEFROMPARTS(Ano, 1, 1), DATEFROMPARTS(Ano, 12, 31), 300.00 FROM #P;

UPDATE t SET PeriodoId = p.Id
FROM Temporadas t
JOIN Campeonatos c ON c.Id = t.CampeonatoId
JOIN #P p ON p.AssociacaoId = c.AssociacaoId AND p.Ano = t.Ano;

DROP TABLE #P;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Temporadas_PeriodosDaAssociacao_PeriodoId",
                table: "Temporadas");

            migrationBuilder.DropTable(
                name: "PeriodosDaAssociacao");

            migrationBuilder.DropIndex(
                name: "IX_Temporadas_PeriodoId",
                table: "Temporadas");

            migrationBuilder.DropColumn(
                name: "PeriodoId",
                table: "Temporadas");
        }
    }
}
