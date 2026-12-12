using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SisMaster.WebApps.WebApi.Data.Migrations
{
    /// <summary>
    /// Domínio 2.0, etapa 3. O custo do sistema ganha a competência (a que período se refere), separada da data do pagamento.
    /// A vigência atual (Inicio/Fim) vira a competência (renomeia, sem perder dado) e a data do pagamento nasce igual ao início.
    /// </summary>
    public partial class CustoComCompetencia : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(name: "Inicio", table: "CustosDoSistema", newName: "CompetenciaInicio");
            migrationBuilder.RenameColumn(name: "Fim", table: "CustosDoSistema", newName: "CompetenciaFim");
            migrationBuilder.AddColumn<DateOnly>(name: "DataDoPagamento", table: "CustosDoSistema", type: "date", nullable: true);
            migrationBuilder.Sql("EXEC(N'UPDATE CustosDoSistema SET DataDoPagamento = CompetenciaInicio;');");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(name: "DataDoPagamento", table: "CustosDoSistema");
            migrationBuilder.RenameColumn(name: "CompetenciaFim", table: "CustosDoSistema", newName: "Fim");
            migrationBuilder.RenameColumn(name: "CompetenciaInicio", table: "CustosDoSistema", newName: "Inicio");
        }
    }
}
