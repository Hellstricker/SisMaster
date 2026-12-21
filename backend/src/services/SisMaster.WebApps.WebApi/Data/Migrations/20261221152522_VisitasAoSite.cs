using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SisMaster.WebApps.WebApi.Data.Migrations
{
    /// <inheritdoc />
    public partial class VisitasAoSite : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "VisitasAoSite",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Dia = table.Column<DateTime>(type: "date", nullable: false),
                    AssociacaoId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Pagina = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    Codigo = table.Column<string>(type: "char(16)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_VisitasAoSite", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_VisitasAoSite_Dia_AssociacaoId",
                table: "VisitasAoSite",
                columns: new[] { "Dia", "AssociacaoId" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "VisitasAoSite");
        }
    }
}
