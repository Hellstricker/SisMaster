using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SisMaster.WebApps.WebApi.Data.Migrations
{
    /// <inheritdoc />
    public partial class CobrancaDoSistema : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "CobrancasDoPeriodo",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PeriodoId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Numero = table.Column<int>(type: "int", nullable: false),
                    GeradaEm = table.Column<DateTime>(type: "datetime2", nullable: false),
                    GeradaPor = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    CustoDoPeriodo = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: false),
                    AssociadosUsados = table.Column<int>(type: "int", nullable: false),
                    MargemPercentual = table.Column<decimal>(type: "decimal(7,2)", precision: 7, scale: 2, nullable: false),
                    ValorBase = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: false),
                    ValorCobrado = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: false),
                    Quantidade = table.Column<int>(type: "int", nullable: false),
                    Observacao = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CobrancasDoPeriodo", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CobrancasDoPeriodo_PeriodosDaAssociacao_PeriodoId",
                        column: x => x.PeriodoId,
                        principalTable: "PeriodosDaAssociacao",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "CustosDoSistema",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Descricao = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    Categoria = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Periodicidade = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    Valor = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: false),
                    Inicio = table.Column<DateOnly>(type: "date", nullable: false),
                    Fim = table.Column<DateOnly>(type: "date", nullable: true),
                    Observacao = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CustosDoSistema", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "PagamentosDaCobranca",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PeriodoId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Data = table.Column<DateOnly>(type: "date", nullable: false),
                    Forma = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Valor = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: false),
                    Observacao = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    RegistradoPor = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    EstornadoEm = table.Column<DateTime>(type: "datetime2", nullable: true),
                    MotivoEstorno = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PagamentosDaCobranca", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PagamentosDaCobranca_PeriodosDaAssociacao_PeriodoId",
                        column: x => x.PeriodoId,
                        principalTable: "PeriodosDaAssociacao",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ParametrosDeCobranca",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PeriodoId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MargemPercentual = table.Column<decimal>(type: "decimal(7,2)", precision: 7, scale: 2, nullable: false),
                    AssociadosPrevistos = table.Column<int>(type: "int", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ParametrosDeCobranca", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ParametrosDeCobranca_PeriodosDaAssociacao_PeriodoId",
                        column: x => x.PeriodoId,
                        principalTable: "PeriodosDaAssociacao",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CobrancasDoPeriodo_PeriodoId_Numero",
                table: "CobrancasDoPeriodo",
                columns: new[] { "PeriodoId", "Numero" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PagamentosDaCobranca_PeriodoId",
                table: "PagamentosDaCobranca",
                column: "PeriodoId");

            migrationBuilder.CreateIndex(
                name: "IX_ParametrosDeCobranca_PeriodoId",
                table: "ParametrosDeCobranca",
                column: "PeriodoId",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CobrancasDoPeriodo");

            migrationBuilder.DropTable(
                name: "CustosDoSistema");

            migrationBuilder.DropTable(
                name: "PagamentosDaCobranca");

            migrationBuilder.DropTable(
                name: "ParametrosDeCobranca");
        }
    }
}
