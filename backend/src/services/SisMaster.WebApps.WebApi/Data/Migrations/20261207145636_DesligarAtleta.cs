using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SisMaster.WebApps.WebApi.Data.Migrations
{
    /// <inheritdoc />
    public partial class DesligarAtleta : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "DesligadoEm",
                table: "Atletas",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "MotivoDoDesligamento",
                table: "Atletas",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ObservacaoDoDesligamento",
                table: "Atletas",
                type: "nvarchar(300)",
                maxLength: 300,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "DesligadoEm",
                table: "Atletas");

            migrationBuilder.DropColumn(
                name: "MotivoDoDesligamento",
                table: "Atletas");

            migrationBuilder.DropColumn(
                name: "ObservacaoDoDesligamento",
                table: "Atletas");
        }
    }
}
