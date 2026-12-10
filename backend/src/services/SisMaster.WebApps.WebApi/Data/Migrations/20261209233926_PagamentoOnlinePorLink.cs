using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SisMaster.WebApps.WebApi.Data.Migrations
{
    /// <inheritdoc />
    public partial class PagamentoOnlinePorLink : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateOnly>(
                name: "DataLimiteDaTaxa",
                table: "Temporadas",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ItemDaCobrancaId",
                table: "PagamentosInscricao",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "PagamentoOnlineAceitaCartao",
                table: "Associacoes",
                type: "bit",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<bool>(
                name: "PagamentoOnlineAceitaPix",
                table: "Associacoes",
                type: "bit",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<bool>(
                name: "PagamentoOnlineBaixaAutomatica",
                table: "Associacoes",
                type: "bit",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<bool>(
                name: "PagamentoOnlineHabilitado",
                table: "Associacoes",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "PagamentoOnlineMaximoDeParcelas",
                table: "Associacoes",
                type: "int",
                nullable: false,
                defaultValue: 12);

            migrationBuilder.AddColumn<bool>(
                name: "PagamentoOnlinePessoaPodeGerar",
                table: "Associacoes",
                type: "bit",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<int>(
                name: "PagamentoOnlineValidadePadraoEmDias",
                table: "Associacoes",
                type: "int",
                nullable: false,
                defaultValue: 7);

            migrationBuilder.CreateTable(
                name: "CobrancasOnline",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Provedor = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    IdExterno = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Url = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    Valor = table.Column<decimal>(type: "decimal(10,2)", precision: 10, scale: 2, nullable: false),
                    Parcelas = table.Column<int>(type: "int", nullable: false),
                    Formas = table.Column<int>(type: "int", nullable: false),
                    Descricao = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    ExpiraEm = table.Column<DateOnly>(type: "date", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    CriadaEm = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CriadaPor = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    AvisarPorEmail = table.Column<bool>(type: "bit", nullable: false),
                    PagaEm = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ProximaConsultaEm = table.Column<DateTime>(type: "datetime2", nullable: true),
                    UltimaConsultaEm = table.Column<DateTime>(type: "datetime2", nullable: true),
                    BaixaFeita = table.Column<bool>(type: "bit", nullable: false),
                    Atencao = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    DetalheDoProvedor = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CobrancasOnline", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ItensDeCobrancaOnline",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CobrancaOnlineId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    InscricaoId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Tipo = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    Valor = table.Column<decimal>(type: "decimal(10,2)", precision: 10, scale: 2, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ItensDeCobrancaOnline", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ItensDeCobrancaOnline_CobrancasOnline_CobrancaOnlineId",
                        column: x => x.CobrancaOnlineId,
                        principalTable: "CobrancasOnline",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CobrancasOnline_Provedor_IdExterno",
                table: "CobrancasOnline",
                columns: new[] { "Provedor", "IdExterno" });

            migrationBuilder.CreateIndex(
                name: "IX_CobrancasOnline_Status_ProximaConsultaEm",
                table: "CobrancasOnline",
                columns: new[] { "Status", "ProximaConsultaEm" });

            migrationBuilder.CreateIndex(
                name: "IX_ItensDeCobrancaOnline_CobrancaOnlineId",
                table: "ItensDeCobrancaOnline",
                column: "CobrancaOnlineId");

            migrationBuilder.CreateIndex(
                name: "IX_ItensDeCobrancaOnline_InscricaoId",
                table: "ItensDeCobrancaOnline",
                column: "InscricaoId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ItensDeCobrancaOnline");

            migrationBuilder.DropTable(
                name: "CobrancasOnline");

            migrationBuilder.DropColumn(
                name: "DataLimiteDaTaxa",
                table: "Temporadas");

            migrationBuilder.DropColumn(
                name: "ItemDaCobrancaId",
                table: "PagamentosInscricao");

            migrationBuilder.DropColumn(
                name: "PagamentoOnlineAceitaCartao",
                table: "Associacoes");

            migrationBuilder.DropColumn(
                name: "PagamentoOnlineAceitaPix",
                table: "Associacoes");

            migrationBuilder.DropColumn(
                name: "PagamentoOnlineBaixaAutomatica",
                table: "Associacoes");

            migrationBuilder.DropColumn(
                name: "PagamentoOnlineHabilitado",
                table: "Associacoes");

            migrationBuilder.DropColumn(
                name: "PagamentoOnlineMaximoDeParcelas",
                table: "Associacoes");

            migrationBuilder.DropColumn(
                name: "PagamentoOnlinePessoaPodeGerar",
                table: "Associacoes");

            migrationBuilder.DropColumn(
                name: "PagamentoOnlineValidadePadraoEmDias",
                table: "Associacoes");
        }
    }
}
