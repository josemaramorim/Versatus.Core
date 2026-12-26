using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Versatus.GestaoFinanceira.Infrastructure.Migrations
{
    /// <summary>
    /// Baseline <b>vazia</b> do épico E5 (mesmo padrão das BaselineE3/E2/E4). Antecipada para a E5-T02 por
    /// decisão do usuário em 2026-12-26: sem ela o teste guarda HasPendingModelChanges ficaria vermelho
    /// até a E5-T08. As tabelas já existem no banco (schema-first): esta migration não cria nem altera
    /// nada — só acrescenta o modelo do E5 ao snapshot. O que o EF geraria aqui (3 CreateTable e 4 índices)
    /// foi descartado.
    /// Modelo conferido contra o banco de dev em 2026-12-26: 63 colunas em FINMOVIMENTO (31),
    /// FINITEMFINANCEIRO (21) e FINITEMFINANCEIROOPERACAO (11), sem divergência de nome, tipo ou nulidade;
    /// PKs e índices iguais aos do banco. FINITEMFINANCEIRO.VALOR (anulável) é mapeada na propriedade privada
    /// ItemFinanceiro.ValorColuna, que lê NULL como 0 (decisão do usuário, 2026-12-26).
    /// Fora do modelo: FINMOVIMENTORATEIO e GLOMANUTENCAORATEIO (rateio do MOD-02, porta pendente — D2).
    /// Histórico: __EFMigrationsHistory_GestaoFinanceira (não registrada no banco nesta tarefa).
    /// </summary>
    public partial class BaselineE5 : Migration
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
