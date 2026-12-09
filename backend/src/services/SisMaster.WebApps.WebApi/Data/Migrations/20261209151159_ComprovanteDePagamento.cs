using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SisMaster.WebApps.WebApi.Data.Migrations
{
    /// <inheritdoc />
    public partial class ComprovanteDePagamento : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "ComprovanteId",
                table: "PagamentosInscricao",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ComprovanteNome",
                table: "PagamentosInscricao",
                type: "nvarchar(150)",
                maxLength: 150,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "ComprovantesDePagamento",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    InscricaoId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Dados = table.Column<byte[]>(type: "varbinary(max)", nullable: false),
                    Tipo = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    NomeOriginal = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    Hash = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    Tamanho = table.Column<int>(type: "int", nullable: false),
                    EnviadoEm = table.Column<DateTime>(type: "datetime2", nullable: false),
                    EnviadoPor = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ComprovantesDePagamento", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ComprovantesDePagamento_Hash",
                table: "ComprovantesDePagamento",
                column: "Hash");

            migrationBuilder.CreateIndex(
                name: "IX_ComprovantesDePagamento_InscricaoId",
                table: "ComprovantesDePagamento",
                column: "InscricaoId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ComprovantesDePagamento");

            migrationBuilder.DropColumn(
                name: "ComprovanteId",
                table: "PagamentosInscricao");

            migrationBuilder.DropColumn(
                name: "ComprovanteNome",
                table: "PagamentosInscricao");
        }
    }
}
