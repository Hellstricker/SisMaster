using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SisMaster.WebApps.WebApi.Data.Migrations
{
    /// <inheritdoc />
    public partial class AssociacaoDiretaEPagamentos : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "Direta",
                table: "AssociacoesDoPeriodo",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "PagamentosDaAssociacao",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AssociacaoDoPeriodoId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Valor = table.Column<decimal>(type: "decimal(10,2)", precision: 10, scale: 2, nullable: false),
                    Data = table.Column<DateOnly>(type: "date", nullable: false),
                    RegistradoEm = table.Column<DateTime>(type: "datetime2", nullable: false),
                    EstornadoEm = table.Column<DateTime>(type: "datetime2", nullable: true),
                    MotivoEstorno = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PagamentosDaAssociacao", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PagamentosDaAssociacao_AssociacoesDoPeriodo_AssociacaoDoPeriodoId",
                        column: x => x.AssociacaoDoPeriodoId,
                        principalTable: "AssociacoesDoPeriodo",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_PagamentosDaAssociacao_AssociacaoDoPeriodoId",
                table: "PagamentosDaAssociacao",
                column: "AssociacaoDoPeriodoId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "PagamentosDaAssociacao");

            migrationBuilder.DropColumn(
                name: "Direta",
                table: "AssociacoesDoPeriodo");
        }
    }
}
