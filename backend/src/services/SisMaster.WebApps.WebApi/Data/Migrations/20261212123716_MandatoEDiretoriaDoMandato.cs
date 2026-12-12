using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SisMaster.WebApps.WebApi.Data.Migrations
{
    /// <inheritdoc />
    public partial class MandatoEDiretoriaDoMandato : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "MandatoId",
                table: "PeriodosDaAssociacao",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "Mandatos",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AssociacaoId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Nome = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    Inicio = table.Column<DateOnly>(type: "date", nullable: false),
                    Fim = table.Column<DateOnly>(type: "date", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Mandatos", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Mandatos_Associacoes_AssociacaoId",
                        column: x => x.AssociacaoId,
                        principalTable: "Associacoes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "CargosDoMandato",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MandatoId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Cargo = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    PessoaId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Nome = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    Inicio = table.Column<DateOnly>(type: "date", nullable: false),
                    Fim = table.Column<DateOnly>(type: "date", nullable: false),
                    Ordem = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CargosDoMandato", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CargosDoMandato_Mandatos_MandatoId",
                        column: x => x.MandatoId,
                        principalTable: "Mandatos",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_PeriodosDaAssociacao_MandatoId",
                table: "PeriodosDaAssociacao",
                column: "MandatoId");

            migrationBuilder.CreateIndex(
                name: "IX_CargosDoMandato_MandatoId_Ordem",
                table: "CargosDoMandato",
                columns: new[] { "MandatoId", "Ordem" });

            migrationBuilder.CreateIndex(
                name: "IX_Mandatos_AssociacaoId_Inicio",
                table: "Mandatos",
                columns: new[] { "AssociacaoId", "Inicio" });

            migrationBuilder.AddForeignKey(
                name: "FK_PeriodosDaAssociacao_Mandatos_MandatoId",
                table: "PeriodosDaAssociacao",
                column: "MandatoId",
                principalTable: "Mandatos",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            // Domínio 2.0, etapa 2: a diretoria que era do período passa a ser do mandato. Uma gestão provisória por associação que já tem
            // cargos, ligada aos períodos com cargos; o usuário ajusta nome e datas depois. Cada cargo mantém o próprio Inicio e Fim.
            migrationBuilder.Sql(@"EXEC(N'
INSERT INTO Mandatos (Id, AssociacaoId, Nome, Inicio, Fim)
SELECT NEWID(), p.AssociacaoId, N''Gestão provisória'', MIN(p.Inicio), CASE WHEN MAX(p.Fim) > ''2026-12-31'' THEN MAX(p.Fim) ELSE ''2026-12-31'' END
FROM PeriodosDaAssociacao p
WHERE EXISTS (SELECT 1 FROM CargosDoPeriodo c WHERE c.PeriodoId = p.Id)
GROUP BY p.AssociacaoId;
UPDATE p SET p.MandatoId = m.Id FROM PeriodosDaAssociacao p JOIN Mandatos m ON m.AssociacaoId = p.AssociacaoId
WHERE EXISTS (SELECT 1 FROM CargosDoPeriodo c WHERE c.PeriodoId = p.Id);
INSERT INTO CargosDoMandato (Id, MandatoId, Cargo, PessoaId, Nome, Inicio, Fim, Ordem)
SELECT c.Id, p.MandatoId, c.Cargo, c.PessoaId, c.Nome, c.Inicio, c.Fim, ROW_NUMBER() OVER (PARTITION BY p.MandatoId ORDER BY p.Inicio, c.Ordem) - 1
FROM CargosDoPeriodo c JOIN PeriodosDaAssociacao p ON p.Id = c.PeriodoId;');");

            migrationBuilder.DropTable(
                name: "CargosDoPeriodo");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "CargosDoPeriodo",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Cargo = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    Fim = table.Column<DateOnly>(type: "date", nullable: false),
                    Inicio = table.Column<DateOnly>(type: "date", nullable: false),
                    Nome = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    Ordem = table.Column<int>(type: "int", nullable: false),
                    PeriodoId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PessoaId = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CargosDoPeriodo", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CargosDoPeriodo_PeriodosDaAssociacao_PeriodoId",
                        column: x => x.PeriodoId,
                        principalTable: "PeriodosDaAssociacao",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CargosDoPeriodo_PeriodoId_Ordem",
                table: "CargosDoPeriodo",
                columns: new[] { "PeriodoId", "Ordem" });

            // Cada cargo volta para o primeiro período do seu mandato (a ligação por mandato não existe antes da 2.0).
            migrationBuilder.Sql(@"EXEC(N'
INSERT INTO CargosDoPeriodo (Id, PeriodoId, Cargo, PessoaId, Nome, Inicio, Fim, Ordem)
SELECT c.Id, (SELECT TOP 1 p.Id FROM PeriodosDaAssociacao p WHERE p.MandatoId = c.MandatoId ORDER BY p.Inicio), c.Cargo, c.PessoaId, c.Nome, c.Inicio, c.Fim, c.Ordem
FROM CargosDoMandato c
WHERE EXISTS (SELECT 1 FROM PeriodosDaAssociacao p WHERE p.MandatoId = c.MandatoId);');");

            migrationBuilder.DropForeignKey(
                name: "FK_PeriodosDaAssociacao_Mandatos_MandatoId",
                table: "PeriodosDaAssociacao");

            migrationBuilder.DropTable(
                name: "CargosDoMandato");

            migrationBuilder.DropTable(
                name: "Mandatos");

            migrationBuilder.DropIndex(
                name: "IX_PeriodosDaAssociacao_MandatoId",
                table: "PeriodosDaAssociacao");

            migrationBuilder.DropColumn(
                name: "MandatoId",
                table: "PeriodosDaAssociacao");

        }
    }
}
