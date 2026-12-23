using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Versatus.GestaoFinanceira.Infrastructure.Migrations
{
    /// <summary>
    /// E2-T07 — baseline <b>vazia</b> do épico E2 (mesmo padrão da BaselineE3, decisão do usuário em
    /// 2026-09-27). As tabelas FINDOMINIO* do legado já existem no banco (schema-first): esta migration
    /// não cria nem altera nada — só acrescenta o modelo do E2 ao snapshot. O que o EF geraria aqui
    /// (7 CreateTable, 10 índices e a FK do ciclo FINDOMINIO ↔ FINDOMINIOPERIODO) foi descartado.
    /// Modelo conferido contra INFORMATION_SCHEMA em 2026-12-23: 98 colunas em FINDOMINIO,
    /// FINDOMINIOPERIODO, FINDOMINIOPERIODOLANCTO, FINDOMINIOPERIODOFECHAMENTO,
    /// FINDOMINIOPERIODOFORMAPAGTO, FINDOMINIOUSUARIO e FINDOMINIORESPONSAVEL, sem divergência de nome,
    /// tipo ou nulidade e sem coluna fora do modelo. As views VWLDOMINIOUSUARIOSUPRIMENTOSANGRIA e
    /// VWRESUMODOMINIOPERIODOFORMAPAGTO (ToView) não geram operação. FINLOGDOMINIOPERIODO não migra (D3).
    /// Histórico: __EFMigrationsHistory_GestaoFinanceira (não registrada no banco nesta tarefa).
    /// </summary>
    public partial class BaselineE2 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Intencionalmente vazio — tabelas do legado já existem (schema-first).
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Intencionalmente vazio — nunca remover tabelas do legado.
        }
    }
}
