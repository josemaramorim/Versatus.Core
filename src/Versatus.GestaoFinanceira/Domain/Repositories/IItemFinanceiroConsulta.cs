namespace Versatus.GestaoFinanceira.Domain.Repositories;

/// <summary>
/// Leituras de outras tabelas que o cadastro do item financeiro precisa (E5-T04a), só leitura.
/// </summary>
public interface IItemFinanceiroConsulta
{
    /// <summary>
    /// FINCLASSE.IDTIPO (SinteticoAnalitico) da classe na filial — ValidacaoSinteticoAnalitico.RetornarValorValido
    /// (acesso.global/View, 410-445), chamado pelo setter ItemFinanceiroOperacao.IdClasse. Null quando não existe.
    /// </summary>
    Task<int?> ObterTipoClasseAsync(int idClasse, int idFilial, CancellationToken cancellationToken = default);

    /// <summary>
    /// Se alguma tabela (fora FINITEMFINANCEIROOPERACAO, que a exclusão apaga) referencia o item pela FK — OP-E5-26:
    /// no legado a FK recusa a exclusão pelo banco.
    /// </summary>
    Task<bool> ItemEmUsoAsync(int idItemFinanceiro, CancellationToken cancellationToken = default);

    /// <summary>GLOTIPOENUMERADO.DESCRICAO — AcessoGlobalFactory.GetLabelEnum (rótulos de VAL-E5-52/53).</summary>
    Task<string?> ObterRotuloEnumeradoAsync(int idEnumerado, CancellationToken cancellationToken = default);
}
