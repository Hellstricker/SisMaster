using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SisMaster.WebApps.WebApi.Data.Migrations
{
    /// <summary>
    /// Domínio 2.0, etapa 1. A temporada passa a ter período obrigatório e deixa de guardar o próprio ano (o ano é o do período);
    /// ganha a data de referência da idade (31/12 do Ano antigo: reproduz o cálculo de antes) e o nome opcional da edição.
    /// A ordem importa: preenche os dados novos a partir de Ano antes de remover a coluna.
    /// </summary>
    public partial class PeriodoObrigatorioEDataDeReferenciaDaIdade : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateOnly>(
                name: "DataDeReferenciaDaIdade",
                table: "Temporadas",
                type: "date",
                nullable: false,
                defaultValue: new DateOnly(1, 1, 1));

            migrationBuilder.AddColumn<string>(
                name: "Edicao",
                table: "Temporadas",
                type: "nvarchar(80)",
                maxLength: 80,
                nullable: true);

            // A idade era medida pelo ano da temporada: a data de referência equivalente é 31/12 desse ano.
            migrationBuilder.Sql("EXEC(N'UPDATE Temporadas SET DataDeReferenciaDaIdade = DATEFROMPARTS(Ano, 12, 31);');");

            // Temporada sem período (não deveria existir desde a 1.9): usa o período da associação que contém o meio do ano dela.
            migrationBuilder.Sql(@"
UPDATE t SET t.PeriodoId = (
    SELECT TOP 1 p.Id FROM PeriodosDaAssociacao p JOIN Campeonatos c ON c.AssociacaoId = p.AssociacaoId
    WHERE c.Id = t.CampeonatoId AND p.Inicio <= DATEFROMPARTS(t.Ano, 7, 1) AND p.Fim >= DATEFROMPARTS(t.Ano, 7, 1))
FROM Temporadas t WHERE t.PeriodoId IS NULL;");
            migrationBuilder.Sql("IF EXISTS (SELECT 1 FROM Temporadas WHERE PeriodoId IS NULL) THROW 50001, 'Há temporadas sem período e nenhum período da associação as cobre. Crie o período e rode de novo.', 1;");

            migrationBuilder.AlterColumn<Guid>(
                name: "PeriodoId",
                table: "Temporadas",
                type: "uniqueidentifier",
                nullable: false,
                oldClrType: typeof(Guid),
                oldType: "uniqueidentifier",
                oldNullable: true);

            migrationBuilder.DropColumn(
                name: "Ano",
                table: "Temporadas");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "Ano",
                table: "Temporadas",
                type: "int",
                nullable: false,
                defaultValue: 0);

            // O ano volta a ser o do início do período (pode diferir do ano antigo digitado à mão).
            migrationBuilder.Sql("EXEC(N'UPDATE t SET t.Ano = YEAR(p.Inicio) FROM Temporadas t JOIN PeriodosDaAssociacao p ON p.Id = t.PeriodoId;');");

            migrationBuilder.AlterColumn<Guid>(
                name: "PeriodoId",
                table: "Temporadas",
                type: "uniqueidentifier",
                nullable: true,
                oldClrType: typeof(Guid),
                oldType: "uniqueidentifier");

            migrationBuilder.DropColumn(
                name: "DataDeReferenciaDaIdade",
                table: "Temporadas");

            migrationBuilder.DropColumn(
                name: "Edicao",
                table: "Temporadas");
        }
    }
}
