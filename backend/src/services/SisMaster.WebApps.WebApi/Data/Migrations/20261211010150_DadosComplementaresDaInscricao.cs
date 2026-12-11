using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SisMaster.WebApps.WebApi.Data.Migrations
{
    /// <inheritdoc />
    public partial class DadosComplementaresDaInscricao : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Bairro",
                table: "Pessoas",
                type: "nvarchar(80)",
                maxLength: 80,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Cep",
                table: "Pessoas",
                type: "nvarchar(8)",
                maxLength: 8,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Cidade",
                table: "Pessoas",
                type: "nvarchar(80)",
                maxLength: 80,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Complemento",
                table: "Pessoas",
                type: "nvarchar(80)",
                maxLength: 80,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ContatoEmergenciaNome",
                table: "Pessoas",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ContatoEmergenciaTelefone",
                table: "Pessoas",
                type: "nvarchar(11)",
                maxLength: 11,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Instagram",
                table: "Pessoas",
                type: "nvarchar(30)",
                maxLength: 30,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Logradouro",
                table: "Pessoas",
                type: "nvarchar(150)",
                maxLength: 150,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "NumeroEndereco",
                table: "Pessoas",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Rg",
                table: "Pessoas",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TipoSanguineo",
                table: "Pessoas",
                type: "nvarchar(10)",
                maxLength: 10,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Uf",
                table: "Pessoas",
                type: "nvarchar(2)",
                maxLength: 2,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "UltimoAnoBasquete",
                table: "Inscricoes",
                type: "int",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Bairro",
                table: "Pessoas");

            migrationBuilder.DropColumn(
                name: "Cep",
                table: "Pessoas");

            migrationBuilder.DropColumn(
                name: "Cidade",
                table: "Pessoas");

            migrationBuilder.DropColumn(
                name: "Complemento",
                table: "Pessoas");

            migrationBuilder.DropColumn(
                name: "ContatoEmergenciaNome",
                table: "Pessoas");

            migrationBuilder.DropColumn(
                name: "ContatoEmergenciaTelefone",
                table: "Pessoas");

            migrationBuilder.DropColumn(
                name: "Instagram",
                table: "Pessoas");

            migrationBuilder.DropColumn(
                name: "Logradouro",
                table: "Pessoas");

            migrationBuilder.DropColumn(
                name: "NumeroEndereco",
                table: "Pessoas");

            migrationBuilder.DropColumn(
                name: "Rg",
                table: "Pessoas");

            migrationBuilder.DropColumn(
                name: "TipoSanguineo",
                table: "Pessoas");

            migrationBuilder.DropColumn(
                name: "Uf",
                table: "Pessoas");

            migrationBuilder.DropColumn(
                name: "UltimoAnoBasquete",
                table: "Inscricoes");
        }
    }
}
