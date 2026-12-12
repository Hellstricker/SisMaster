using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SisMaster.WebApps.WebApi.Data.Migrations
{
    /// <inheritdoc />
    public partial class SegurancaELgpd : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "AssociacaoId",
                table: "Inscricoes",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.CreateTable(
                name: "ConsentimentosRegistrados",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PessoaId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PeriodoId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    InscricaoId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Finalidade = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    Versao = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    ConcedidoEm = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ConsentimentosRegistrados", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ConsentimentosRegistrados_Pessoas_PessoaId",
                        column: x => x.PessoaId,
                        principalTable: "Pessoas",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ConsentimentosRegistrados_PeriodosDaAssociacao_PeriodoId",
                        column: x => x.PeriodoId,
                        principalTable: "PeriodosDaAssociacao",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "FichasDeSaude",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TipoSanguineo = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: true),
                    ContatoEmergenciaNome = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    ContatoEmergenciaTelefone = table.Column<string>(type: "nvarchar(11)", maxLength: 11, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FichasDeSaude", x => x.Id);
                    table.ForeignKey(
                        name: "FK_FichasDeSaude_Pessoas_Id",
                        column: x => x.Id,
                        principalTable: "Pessoas",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Inscricoes_AssociacaoId",
                table: "Inscricoes",
                column: "AssociacaoId");

            migrationBuilder.CreateIndex(
                name: "IX_ConsentimentosRegistrados_InscricaoId",
                table: "ConsentimentosRegistrados",
                column: "InscricaoId");

            migrationBuilder.CreateIndex(
                name: "IX_ConsentimentosRegistrados_PeriodoId",
                table: "ConsentimentosRegistrados",
                column: "PeriodoId");

            migrationBuilder.CreateIndex(
                name: "IX_ConsentimentosRegistrados_PessoaId_PeriodoId_Finalidade",
                table: "ConsentimentosRegistrados",
                columns: new[] { "PessoaId", "PeriodoId", "Finalidade" });

            // Associação de cada ficha (a do campeonato da temporada), que sustenta o filtro global.
            migrationBuilder.Sql(@"EXEC(N'
UPDATE i SET i.AssociacaoId = c.AssociacaoId
FROM Inscricoes i JOIN Temporadas t ON t.Id = i.TemporadaId JOIN Campeonatos c ON c.Id = t.CampeonatoId')");

            // Ficha de saúde: quem tem tipo sanguíneo ou contato de emergência ganha a linha própria (mesma chave da pessoa).
            migrationBuilder.Sql(@"EXEC(N'
INSERT INTO FichasDeSaude (Id, TipoSanguineo, ContatoEmergenciaNome, ContatoEmergenciaTelefone)
SELECT Id, TipoSanguineo, ContatoEmergenciaNome, ContatoEmergenciaTelefone FROM Pessoas
WHERE TipoSanguineo IS NOT NULL OR ContatoEmergenciaNome IS NOT NULL OR ContatoEmergenciaTelefone IS NOT NULL')");

            // Autorizações: cada ficha já enviada vira o registro do aceite de dados e, quando houve, do aceite de imagem, valendo para o período da temporada.
            migrationBuilder.Sql(@"EXEC(N'
INSERT INTO ConsentimentosRegistrados (Id, PessoaId, PeriodoId, InscricaoId, Finalidade, Versao, ConcedidoEm)
SELECT NEWID(), i.PessoaId, t.PeriodoId, i.Id, ''TratamentoDeDados'', ISNULL(i.VersaoTermos, ''?''), i.ConsentimentoLgpdEm FROM Inscricoes i JOIN Temporadas t ON t.Id = i.TemporadaId;
INSERT INTO ConsentimentosRegistrados (Id, PessoaId, PeriodoId, InscricaoId, Finalidade, Versao, ConcedidoEm)
SELECT NEWID(), i.PessoaId, t.PeriodoId, i.Id, ''UsoDeImagem'', ISNULL(i.VersaoTermos, ''?''), i.ConsentimentoImagemEm FROM Inscricoes i JOIN Temporadas t ON t.Id = i.TemporadaId WHERE i.ConsentimentoImagemEm IS NOT NULL')");

            migrationBuilder.DropColumn(name: "ContatoEmergenciaNome", table: "Pessoas");
            migrationBuilder.DropColumn(name: "ContatoEmergenciaTelefone", table: "Pessoas");
            migrationBuilder.DropColumn(name: "TipoSanguineo", table: "Pessoas");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ConsentimentosRegistrados");

            migrationBuilder.DropIndex(
                name: "IX_Inscricoes_AssociacaoId",
                table: "Inscricoes");

            migrationBuilder.DropColumn(
                name: "AssociacaoId",
                table: "Inscricoes");

            migrationBuilder.AddColumn<string>(
                name: "ContatoEmergenciaNome",
                table: "Pessoas",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ContatoEmergenciaTelefone",
                table: "Pessoas",
                type: "nvarchar(11)",
                maxLength: 11,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TipoSanguineo",
                table: "Pessoas",
                type: "nvarchar(10)",
                maxLength: 10,
                nullable: true);

            migrationBuilder.Sql(@"EXEC(N'
UPDATE p SET p.TipoSanguineo = f.TipoSanguineo, p.ContatoEmergenciaNome = f.ContatoEmergenciaNome, p.ContatoEmergenciaTelefone = f.ContatoEmergenciaTelefone
FROM Pessoas p JOIN FichasDeSaude f ON f.Id = p.Id')");

            migrationBuilder.DropTable(
                name: "FichasDeSaude");
        }
    }
}
