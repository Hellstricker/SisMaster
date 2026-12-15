using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SisMaster.WebApps.WebApi.Data.Migrations
{
    /// <inheritdoc />
    public partial class MailingDaAssociacao : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "CampanhasDeMailing",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AssociacaoId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Assunto = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    Mensagem = table.Column<string>(type: "nvarchar(max)", maxLength: 5000, nullable: false),
                    TextoDoBotao = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    Destino = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    EnderecoDoDestino = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    IdNoMailchimp = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    Situacao = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    CriadaEm = table.Column<DateTime>(type: "datetime2", nullable: false),
                    AtualizadaEm = table.Column<DateTime>(type: "datetime2", nullable: false),
                    TesteEnviadoEm = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DisparadaEm = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DisparadaPor = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    DestinatariosNoDisparo = table.Column<int>(type: "int", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CampanhasDeMailing", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CampanhasDeMailing_Associacoes_AssociacaoId",
                        column: x => x.AssociacaoId,
                        principalTable: "Associacoes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ConfiguracoesDeMailing",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AssociacaoId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ChaveProtegida = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    Servidor = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    IdDoPublico = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    NomeDoRemetente = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    EmailDoRemetente = table.Column<string>(type: "nvarchar(254)", maxLength: 254, nullable: false),
                    AtualizadaEm = table.Column<DateTime>(type: "datetime2", nullable: false),
                    SaidasAtualizadasEm = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ConfiguracoesDeMailing", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ConfiguracoesDeMailing_Associacoes_AssociacaoId",
                        column: x => x.AssociacaoId,
                        principalTable: "Associacoes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "SaidasDoMailing",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AssociacaoId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Email = table.Column<string>(type: "nvarchar(254)", maxLength: 254, nullable: false),
                    Motivo = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    RegistradaEm = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SaidasDoMailing", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SaidasDoMailing_Associacoes_AssociacaoId",
                        column: x => x.AssociacaoId,
                        principalTable: "Associacoes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CampanhasDeMailing_AssociacaoId_CriadaEm",
                table: "CampanhasDeMailing",
                columns: new[] { "AssociacaoId", "CriadaEm" });

            migrationBuilder.CreateIndex(
                name: "IX_ConfiguracoesDeMailing_AssociacaoId",
                table: "ConfiguracoesDeMailing",
                column: "AssociacaoId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SaidasDoMailing_AssociacaoId_Email",
                table: "SaidasDoMailing",
                columns: new[] { "AssociacaoId", "Email" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CampanhasDeMailing");

            migrationBuilder.DropTable(
                name: "ConfiguracoesDeMailing");

            migrationBuilder.DropTable(
                name: "SaidasDoMailing");
        }
    }
}
