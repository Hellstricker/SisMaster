using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SisMaster.WebApps.WebApi.Data.Migrations
{
    /// <inheritdoc />
    public partial class PedidosDeCorrecaoDeDados : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "PedidosDeCorrecaoDeDados",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PessoaId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Campo = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    ValorAtual = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    ValorNovo = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    Motivo = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                    CriadoEm = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Situacao = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    DecididoEm = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DecididoPor = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    MotivoDaDecisao = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PedidosDeCorrecaoDeDados", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PedidosDeCorrecaoDeDados_Pessoas_PessoaId",
                        column: x => x.PessoaId,
                        principalTable: "Pessoas",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_PedidosDeCorrecaoDeDados_PessoaId_Situacao",
                table: "PedidosDeCorrecaoDeDados",
                columns: new[] { "PessoaId", "Situacao" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "PedidosDeCorrecaoDeDados");
        }
    }
}
