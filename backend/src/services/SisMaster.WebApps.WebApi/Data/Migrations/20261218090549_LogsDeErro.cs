using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SisMaster.WebApps.WebApi.Data.Migrations
{
    /// <inheritdoc />
    public partial class LogsDeErro : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "RegistrosDeErro",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Em = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Gravidade = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    Origem = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    Modelo = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                    Mensagem = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    Detalhe = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    AssociacaoId = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RegistrosDeErro", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_RegistrosDeErro_AssociacaoId_Em",
                table: "RegistrosDeErro",
                columns: new[] { "AssociacaoId", "Em" });

            migrationBuilder.CreateIndex(
                name: "IX_RegistrosDeErro_Em",
                table: "RegistrosDeErro",
                column: "Em");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "RegistrosDeErro");
        }
    }
}
