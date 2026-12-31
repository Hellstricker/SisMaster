using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SisMaster.WebApps.WebApi.Data.Migrations
{
    /// <inheritdoc />
    public partial class RemoveAdesoes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // trava de segurança: a ficha "só associação" precisa ter sido convertida em pedido direto (botão da 2.28.0); senão a tabela perderia esses pedidos
            migrationBuilder.Sql(
                "IF EXISTS (SELECT 1 FROM Adesoes WHERE SemCategoria = 1) " +
                "THROW 50000, N'Ainda existem fichas so associacao. Converta-as em Associados do periodo (Converter fichas antigas, versao 2.28.0) antes de aplicar esta versao.', 1;");

            migrationBuilder.DropTable(
                name: "Adesoes");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Adesoes",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    InscricaoId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MotivoRecusa = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    PeriodoId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PessoaId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RecusadaEm = table.Column<DateTime>(type: "datetime2", nullable: true),
                    SemCategoria = table.Column<bool>(type: "bit", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false)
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
        }
    }
}
