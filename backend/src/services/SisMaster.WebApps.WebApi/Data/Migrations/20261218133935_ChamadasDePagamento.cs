using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SisMaster.WebApps.WebApi.Data.Migrations
{
    /// <inheritdoc />
    public partial class ChamadasDePagamento : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "RegistrosDeChamada",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Em = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Provedor = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Operacao = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    Metodo = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    Url = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    StatusHttp = table.Column<int>(type: "int", nullable: true),
                    DuracaoEmMs = table.Column<int>(type: "int", nullable: false),
                    Sucesso = table.Column<bool>(type: "bit", nullable: false),
                    Requisicao = table.Column<string>(type: "nvarchar(max)", maxLength: 4020, nullable: false),
                    Resposta = table.Column<string>(type: "nvarchar(max)", maxLength: 4020, nullable: false),
                    AssociacaoId = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RegistrosDeChamada", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_RegistrosDeChamada_AssociacaoId_Em",
                table: "RegistrosDeChamada",
                columns: new[] { "AssociacaoId", "Em" });

            migrationBuilder.CreateIndex(
                name: "IX_RegistrosDeChamada_Em",
                table: "RegistrosDeChamada",
                column: "Em");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "RegistrosDeChamada");
        }
    }
}
