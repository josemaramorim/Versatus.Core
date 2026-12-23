using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Versatus.GestaoFinanceira.Infrastructure.Migrations
{
    /// <summary>
    /// Baseline <b>vazia</b> do épico E4 (mesmo padrão das BaselineE3/E2). Antecipada para a E4-T03 por
    /// decisão do usuário em 2026-12-23: sem ela o teste guarda HasPendingModelChanges ficaria vermelho
    /// até a E4-T10. As tabelas do documento já existem no banco (schema-first): esta migration não cria
    /// nem altera nada — só acrescenta o modelo do E4 ao snapshot. O que o EF geraria aqui (10 CreateTable,
    /// 12 índices e as FKs internas do módulo) foi descartado.
    /// Modelo conferido contra legacy-schema/fin_columns.txt e o banco de dev em 2026-12-23: 157 colunas em
    /// FINDOCUMENTO, FINDOCUMENTOTRIBUTO, FINDOCTOITEMFINANCEIRO, FINDOCUMENTOCARTAO, FINDOCUMENTOCOMISSIONADO,
    /// FINDOCTOCANCELADO, FINDOCTOCANCELADOPARCELA, FINDOCUMENTOPARCELA, FINDOCUMENTOMOVTO e
    /// FINDOCTOMOVTOITEMFINANCEIRO, sem divergência de nome, tipo ou nulidade; PKs iguais às do banco.
    /// Fora do modelo: FINDOCUMENTOPARCELA.IDGLOINDICEECONOMICO e FINDOCUMENTOMOVTO.IDFINLIQUIDACAOESTORNO
    /// (nunca gravadas pelo legado — DÚVIDA-E4-9) e FINDOCUMENTOPARCELAIMAGEM (E14).
    /// Histórico: __EFMigrationsHistory_GestaoFinanceira (não registrada no banco nesta tarefa).
    /// </summary>
    public partial class BaselineE4 : Migration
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
