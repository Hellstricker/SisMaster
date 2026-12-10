using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SisMaster.WebApps.WebApi.Data.Migrations
{
    /// <inheritdoc />
    public partial class AnuidadeNoPagamento : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "ValorAnuidade",
                table: "PagamentosInscricao",
                type: "decimal(10,2)",
                precision: 10,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            // A taxa de uma temporada de associados passa a ser a anuidade do período (que já foi criada com R$ 300,00 na migração anterior).
            // Só se muda a temporada que ainda não recebeu nenhuma taxa: nas que já têm taxa paga, ela continua abatendo o valor final das fichas,
            // então reclassificá-la como anuidade faria cada atleta passar a dever esse valor de novo.
            migrationBuilder.Sql(@"
                UPDATE t SET TaxaInscricao = NULL
                FROM Temporadas t
                WHERE t.Publico = 0 AND t.TaxaInscricao IS NOT NULL AND t.PeriodoId IS NOT NULL
                  AND NOT EXISTS (SELECT 1 FROM PagamentosInscricao p JOIN Inscricoes i ON i.Id = p.InscricaoId
                                  WHERE i.TemporadaId = t.Id AND p.Tipo = 'Taxa' AND p.EstornadoEm IS NULL);");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ValorAnuidade",
                table: "PagamentosInscricao");
        }
    }
}
