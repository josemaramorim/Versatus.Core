using Versatus.SharedKernel.Enums;

namespace Versatus.GestaoFinanceira.Application.Ports;

// Portas das formas de pagamento de movimento (E5-T04c1). Leitura simples de cadastros do MOD-02 (adapter SQL só
// leitura, mesma política do E4): GLOFORMAPAGAMENTO, GLOFORMAPAGAMENTOFILIAL, GLOINSTITUICAOFINANCEIRAFILIAL,
// FINCONTABANCARIA, VWLCAIXABANCOUSUARIO, GLOENTIDADESALDO, GLOBANDEIRACARTAO e GLOBANCO; na validação do cartão
// (E5-T04c2), GLOREGRACARTAO(+VIGENCIA, +VIGENCIATAXA, +VIGENCIATAXABANDEIRA) e GLOCONDICAOPAGAMENTO.

/// <summary>A forma de pagamento (GLOFORMAPAGAMENTO) com o que as formas de movimento leem.</summary>
/// <param name="ReceberDadosFilial">GLOFORMAPAGAMENTO.RECEBERDADOSFILIAL.</param>
/// <param name="IdIndicadorParcelaCartaoCredito">IDINDICADORPARCELACARTAOCREDITO (NULL = enum zerado do legado).</param>
public sealed record FormaPagamentoInfo(
    int IdFormaPagamento,
    string Descricao,
    FormaPagtoTipo Tipo,
    bool Ativo,
    bool UsaIntegracaoEletronica,
    bool ReceberDadosFilial,
    IndicadorParcelaCartaoCredito? IdIndicadorParcelaCartaoCredito);

/// <summary>
/// FormaPagamento.FormaPagamentoFilial (FormaPagamento.cs:852-865): a linha de GLOFORMAPAGAMENTOFILIAL da forma na
/// filial e empresa logadas (RetornarListaFiliais:279-297, a primeira).
/// </summary>
/// <param name="IdContaBancaria">IDFINCAIXABANCO.</param>
public sealed record FormaPagamentoFilialInfo(
    int? IdRegraCartao,
    int? IdInstituicaoFinanceiraSped,
    int? IdContaBancaria,
    bool GerarControleCartao);

/// <summary>
/// InstituicaoFinanceira.InstituicaoFinanceiraFilial (InstituicaoFinanceira.cs:468-478): a linha de
/// GLOINSTITUICAOFINANCEIRAFILIAL na filial logada. Sem a linha o legado instancia uma vazia — aqui, conta null.
/// </summary>
/// <param name="IdContaBancaria">IDFINCAIXABANCO.</param>
/// <param name="ContaBancariaExiste">InstituicaoFinanceiraFilial.ContaBancaria não nulo (a FINCONTABANCARIA existe).</param>
public sealed record InstituicaoFinanceiraFilialInfo(int? IdContaBancaria, bool ContaBancariaExiste);

/// <summary>A regra de cartão (GLOREGRACARTAO) no que a validação do cartão lê.</summary>
public sealed record RegraCartaoInfo(int IdRegraCartao, string Descricao, bool UsaTaxaCartao);

/// <summary>Uma taxa da vigência da regra de cartão (GLOREGRACARTAOVIGENCIATAXA).</summary>
/// <param name="IdOperador">IDOPERADOR (Operadores: Igual 271, Diferente 272, MaiorQue 273, MaiorIgualQue 274, MenorQue 275, MenorIgualQue 276).</param>
public sealed record RegraCartaoTaxaInfo(int IdRegraCartaoVigenciaTaxa, int NumeroParcela, int IdOperador, decimal Taxa, bool UsaTaxaBandeira);

/// <summary>A condição de pagamento (GLOCONDICAOPAGAMENTO) no que a validação do movimento de cartão lê.</summary>
public sealed record CondicaoMovimentoCartaoInfo(int IdCondicaoPagamento, string Descricao, CondicaoPagtoTipo? Tipo, Disponibilidade? Disponibilidade, bool AlteraParcelas);

/// <summary>Cadastros do MOD-02 lidos pelas formas de pagamento de movimento (só leitura, filial/empresa do contexto).</summary>
public interface IFormaPagamentoCadastroConsulta
{
    Task<FormaPagamentoInfo?> ObterFormaPagamentoAsync(int idFormaPagamento, CancellationToken cancellationToken = default);

    /// <summary>FormaPagamento.RetornarFormaTipo (FormaPagamento.cs:883-893): a primeira forma do tipo (menor id).</summary>
    Task<FormaPagamentoInfo?> ObterFormaPagamentoDoTipoAsync(FormaPagtoTipo tipo, CancellationToken cancellationToken = default);

    Task<FormaPagamentoFilialInfo?> ObterFormaPagamentoFilialAsync(int idFormaPagamento, CancellationToken cancellationToken = default);

    Task<InstituicaoFinanceiraFilialInfo?> ObterInstituicaoFinanceiraFilialAsync(int idInstituicaoFinanceira, CancellationToken cancellationToken = default);

    /// <summary>
    /// FormaMovInfoDinheiro/Pix.GetCaixaBancoVinculadoUsuario: os IDFINCAIXABANCO de VWLCAIXABANCOUSUARIO da filial,
    /// do tipo de conta e com <c>USUARIO LIKE '%|{idUsuario}|%'</c>.
    /// </summary>
    Task<IReadOnlyList<int>> ListarCaixasBancoVinculadosUsuarioAsync(int idTipoConta, CancellationToken cancellationToken = default);

    /// <summary>
    /// EntidadeSaldo.RetornarSaldo com TipoSaldo.Atual e data inicial informada (EntidadeSaldo.cs:195-236): a última
    /// linha de GLOENTIDADESALDO (filial, entidade, tipo) com DATAMOVTO &lt;= data do sistema;
    /// Arredondar(SALDOANTERIOR + TOTALCREDITO − TOTALDEBITO, 2). Sem linha = 0.
    /// </summary>
    Task<decimal> ObterSaldoAtualEntidadeAsync(int idEntidade, int idTipoEntidade, DateTime dataSistema, CancellationToken cancellationToken = default);

    Task<string?> ObterDescricaoBandeiraCartaoAsync(int idBandeiraCartao, CancellationToken cancellationToken = default);

    Task<string?> ObterDescricaoBancoAsync(int idBanco, CancellationToken cancellationToken = default);

    // ---- Validação do cartão (E5-T04c2) ----

    Task<RegraCartaoInfo?> ObterRegraCartaoAsync(int idRegraCartao, CancellationToken cancellationToken = default);

    /// <summary>
    /// RegraCartao.GetRegraCartaoVigencia → Vigencia.RetornarVigencia (Vigencia.cs:117-146): a primeira vigência da regra
    /// com VIGENCIAINICIO &lt;= data e (VIGENCIAFIM &gt;= data ou nula); devolve as taxas dela (RegraCartaoVigencia.Taxas, na
    /// ordem do id). Null sem vigência.
    /// </summary>
    Task<IReadOnlyList<RegraCartaoTaxaInfo>?> ListarTaxasVigentesRegraCartaoAsync(int idRegraCartao, DateTime dataBase, CancellationToken cancellationToken = default);

    /// <summary>RegraCartaoVigenciaTaxa.GetTaxa (283-307): a taxa da bandeira (GLOREGRACARTAOVIGENCIATAXABANDEIRA); null sem linha.</summary>
    Task<decimal?> ObterTaxaBandeiraAsync(int idRegraCartaoVigenciaTaxa, int idBandeiraCartao, CancellationToken cancellationToken = default);

    Task<CondicaoMovimentoCartaoInfo?> ObterCondicaoPagamentoAsync(int idCondicaoPagamento, CancellationToken cancellationToken = default);
}
