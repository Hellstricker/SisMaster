using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SisMaster.WebApps.WebApi.Data.Migrations
{
    /// <inheritdoc />
    public partial class AdesaoEVinculoDoPeriodo : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Adesoes",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    InscricaoId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PessoaId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PeriodoId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    SemCategoria = table.Column<bool>(type: "bit", nullable: false),
                    RecusadaEm = table.Column<DateTime>(type: "datetime2", nullable: true),
                    MotivoRecusa = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Adesoes", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Adesoes_Inscricoes_InscricaoId",
                        column: x => x.InscricaoId,
                        principalTable: "Inscricoes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_Adesoes_PeriodosDaAssociacao_PeriodoId",
                        column: x => x.PeriodoId,
                        principalTable: "PeriodosDaAssociacao",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Adesoes_Pessoas_PessoaId",
                        column: x => x.PessoaId,
                        principalTable: "Pessoas",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Vinculos",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PessoaId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PeriodoId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Desde = table.Column<DateOnly>(type: "date", nullable: false),
                    Origem = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Vinculos", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Vinculos_PeriodosDaAssociacao_PeriodoId",
                        column: x => x.PeriodoId,
                        principalTable: "PeriodosDaAssociacao",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Vinculos_Pessoas_PessoaId",
                        column: x => x.PessoaId,
                        principalTable: "Pessoas",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Adesoes_InscricaoId",
                table: "Adesoes",
                column: "InscricaoId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Adesoes_PeriodoId_PessoaId",
                table: "Adesoes",
                columns: new[] { "PeriodoId", "PessoaId" });

            migrationBuilder.CreateIndex(
                name: "IX_Adesoes_PessoaId",
                table: "Adesoes",
                column: "PessoaId");

            migrationBuilder.CreateIndex(
                name: "IX_Vinculos_PeriodoId",
                table: "Vinculos",
                column: "PeriodoId");

            migrationBuilder.CreateIndex(
                name: "IX_Vinculos_PessoaId_PeriodoId",
                table: "Vinculos",
                columns: new[] { "PessoaId", "PeriodoId" },
                unique: true);

            // Adesões: toda ficha que já teve andamento de associação (só associação, aprovada, efetivada ou recusada) vira uma adesão do período da temporada.
            migrationBuilder.Sql(@"EXEC(N'
INSERT INTO Adesoes (Id, InscricaoId, PessoaId, PeriodoId, Status, SemCategoria, RecusadaEm, MotivoRecusa)
SELECT NEWID(), i.Id, i.PessoaId, t.PeriodoId,
       CASE i.StatusAssociacao WHEN 1 THEN ''AguardandoPagamento'' WHEN 2 THEN ''Efetivada'' WHEN 3 THEN ''Recusada'' ELSE ''Pendente'' END,
       i.SoAssociacao, i.AssociacaoRecusadaEm, i.MotivoRecusaAssociacao
FROM Inscricoes i JOIN Temporadas t ON t.Id = i.TemporadaId
WHERE i.SoAssociacao = 1 OR i.StatusAssociacao <> 0 OR i.AssociacaoRecusadaEm IS NOT NULL')");

            // Vínculos: quem já era associado (ficha de temporada de associados com pedido ou adesão efetivados) ganha o vínculo do período.
            // Desde = primeiro pagamento de taxa ativo; sem pagamento, o início do período. O financeiro não é exigido.
            migrationBuilder.Sql(@"EXEC(N'
INSERT INTO Vinculos (Id, PessoaId, PeriodoId, Desde, Origem)
SELECT NEWID(), x.PessoaId, x.PeriodoId,
       COALESCE((SELECT MIN(p.Data) FROM PagamentosInscricao p JOIN Inscricoes i2 ON i2.Id = p.InscricaoId
                 JOIN Temporadas t2 ON t2.Id = i2.TemporadaId
                 WHERE i2.PessoaId = x.PessoaId AND t2.PeriodoId = x.PeriodoId AND t2.Publico <> 1 AND p.Tipo = ''Taxa'' AND p.EstornadoEm IS NULL), per.Inicio),
       ''Migracao''
FROM (
    SELECT DISTINCT i.PessoaId, t.PeriodoId
    FROM Inscricoes i JOIN Temporadas t ON t.Id = i.TemporadaId
    WHERE t.Publico <> 1
      AND (i.StatusAssociacao = 2 OR EXISTS (SELECT 1 FROM InscricoesCategorias c WHERE c.InscricaoId = i.Id AND c.Status = ''Efetivada''))
) x JOIN PeriodosDaAssociacao per ON per.Id = x.PeriodoId')");

            migrationBuilder.DropColumn(name: "AssociacaoRecusadaEm", table: "Inscricoes");
            migrationBuilder.DropColumn(name: "MotivoRecusaAssociacao", table: "Inscricoes");
            migrationBuilder.DropColumn(name: "SoAssociacao", table: "Inscricoes");
            migrationBuilder.DropColumn(name: "StatusAssociacao", table: "Inscricoes");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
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

            migrationBuilder.Sql(@"EXEC(N'
UPDATE i SET i.SoAssociacao = a.SemCategoria,
             i.StatusAssociacao = CASE a.Status WHEN ''AguardandoPagamento'' THEN 1 WHEN ''Efetivada'' THEN 2 WHEN ''Recusada'' THEN 3 ELSE 0 END,
             i.AssociacaoRecusadaEm = a.RecusadaEm, i.MotivoRecusaAssociacao = a.MotivoRecusa
FROM Inscricoes i JOIN Adesoes a ON a.InscricaoId = i.Id')");

            migrationBuilder.DropTable(
                name: "Adesoes");

            migrationBuilder.DropTable(
                name: "Vinculos");
        }
    }
}
