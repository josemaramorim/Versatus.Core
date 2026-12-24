using Versatus.GestaoFinanceira.Application.Bases;
using Versatus.GestaoFinanceira.Application.Ports;
using Versatus.SharedKernel.Enums;

namespace Versatus.GestaoFinanceira.Tests.E4;

/// <summary>Cadastros em memória: por padrão um documento a receber da entidade 99, operação 4, tipo 3 e condição 5 passa em tudo.</summary>
internal sealed class CadastroDocumentoFalso : ICadastroDocumentoConsulta
{
    public Dictionary<int, OperacaoDocumentoInfo> Operacoes { get; } = new() { [4] = new(4, (int)OperacaoTipo.Receber, "Op receber") };
    public Dictionary<int, EntidadePapeis> Entidades { get; } = new() { [99] = new(true, false, false) };
    public Dictionary<int, TipoDocumentoInfo> TiposDocumento { get; } = new() { [3] = new(3, "Duplicata", false, DisponibilidadeTipoDocumento.Ambos) };
    public Dictionary<int, CondicaoPagamentoInfo> Condicoes { get; } = new() { [5] = new(5, Disponibilidade.Ambas) };
    public Dictionary<int, ClienteFinanceiroInfo> Clientes { get; } = new() { [99] = new(false, true, 2) };
    public Dictionary<int, ItemFinanceiroInfo> ItensTaxaCartao { get; } = [];
    public Dictionary<int, List<int>> OperacoesDoItem { get; } = [];
    public List<ItemFinanceiroInfo> ItensPadrao { get; } = [];
    public Dictionary<int, CondicaoParcelamento> CondicoesParcelamento { get; } = [];
    public Dictionary<int, CondicaoGeracao> CondicoesGeracao { get; } = [];
    public Dictionary<int, EntidadeHistoricoInfo> EntidadesHistorico { get; } = [];
    public Dictionary<int, FormaCobrancaTipo> FormasCobranca { get; } = [];
    public Dictionary<int, bool> UsuariosRequerLiberacao { get; } = [];
    public Dictionary<(int, OperacaoTipo), OperacaoPadraoInfo> OperacoesPadrao { get; } = [];
    public Dictionary<int, List<int>> TributosOperacao { get; } = [];
    public Dictionary<int, TributoInfo> Tributos { get; } = [];
    public Dictionary<int, ComissionadoPadraoInfo> ComissionadosPadrao { get; } = [];
    public Dictionary<(int, PagarReceberTipo), CondicaoPadraoEntidadeInfo> CondicoesPadrao { get; } = [];

    private static readonly Dictionary<int, string> Rotulos = new()
    {
        [(int)PagarReceberTipo.Pagar] = "Pagar",
        [(int)PagarReceberTipo.Receber] = "Receber",
        [(int)PagarReceberTipo.MovimentoCartao] = "Movimento cartão",
        [(int)Disponibilidade.Pagamento] = "Pagamento",
        [(int)Disponibilidade.Recebimento] = "Recebimento",
        [(int)SituacaoDocumento.Liquidado] = "Liquidado",
        [(int)SituacaoDocumento.LiquidadoParcial] = "Liquidado parcial",
        [(int)SituacaoDocumento.Cancelado] = "Cancelado",
    };

    public Task<OperacaoDocumentoInfo?> ObterOperacaoAsync(int idOperacao, CancellationToken cancellationToken = default)
        => Task.FromResult(Operacoes.GetValueOrDefault(idOperacao));

    public Task<EntidadePapeis?> ObterEntidadeAsync(int idEntidade, CancellationToken cancellationToken = default)
        => Task.FromResult(Entidades.GetValueOrDefault(idEntidade));

    public Task<TipoDocumentoInfo?> ObterTipoDocumentoAsync(int idTipoDocumento, CancellationToken cancellationToken = default)
        => Task.FromResult(TiposDocumento.GetValueOrDefault(idTipoDocumento));

    public Task<CondicaoPagamentoInfo?> ObterCondicaoPagamentoAsync(int idCondicaoPagamento, CancellationToken cancellationToken = default)
        => Task.FromResult(Condicoes.GetValueOrDefault(idCondicaoPagamento));

    public Task<CondicaoParcelamento?> ObterCondicaoParcelamentoAsync(int idCondicaoPagamento, CancellationToken cancellationToken = default)
        => Task.FromResult(CondicoesParcelamento.GetValueOrDefault(idCondicaoPagamento));

    public Task<CondicaoGeracao?> ObterCondicaoGeracaoAsync(int idCondicaoPagamento, CancellationToken cancellationToken = default)
        => Task.FromResult(CondicoesGeracao.GetValueOrDefault(idCondicaoPagamento));

    public Task<ClienteFinanceiroInfo?> ObterClienteAsync(int idCliente, CancellationToken cancellationToken = default)
        => Task.FromResult(Clientes.GetValueOrDefault(idCliente));

    public Task<ItemFinanceiroInfo?> ObterItemTaxaCartaoAsync(int idOperacao, CancellationToken cancellationToken = default)
        => Task.FromResult(ItensTaxaCartao.GetValueOrDefault(idOperacao));

    public Task<ItemFinanceiroInfo?> ObterItemFinanceiroAsync(int idItemFinanceiro, CancellationToken cancellationToken = default)
        => Task.FromResult(ItensPadrao.FirstOrDefault(i => i.IdItemFinanceiro == idItemFinanceiro));

    public Task<IReadOnlyList<int>> ListarOperacoesDoItemAsync(int idItemFinanceiro, CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<int>>(OperacoesDoItem.GetValueOrDefault(idItemFinanceiro) ?? []);

    public Task<IReadOnlyList<ItemFinanceiroInfo>> ListarItensFinanceirosPadraoAsync(CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<ItemFinanceiroInfo>>(ItensPadrao);

    public Task<EntidadeHistoricoInfo?> ObterEntidadeHistoricoAsync(int idEntidade, CancellationToken cancellationToken = default)
        => Task.FromResult(EntidadesHistorico.GetValueOrDefault(idEntidade));

    public Task<FormaCobrancaTipo?> ObterTipoFormaCobrancaAsync(int idFormaCobranca, CancellationToken cancellationToken = default)
        => Task.FromResult(FormasCobranca.TryGetValue(idFormaCobranca, out var t) ? t : (FormaCobrancaTipo?)null);

    public Task<bool?> UsuarioRequerLiberacaoAsync(int idUsuario, CancellationToken cancellationToken = default)
        => Task.FromResult(UsuariosRequerLiberacao.TryGetValue(idUsuario, out var r) ? r : (bool?)null);

    public Task<string?> ObterRotuloEnumeradoAsync(int idEnumerado, CancellationToken cancellationToken = default)
        => Task.FromResult(Rotulos.GetValueOrDefault(idEnumerado));

    public Task<OperacaoPadraoInfo?> ObterOperacaoPadraoAsync(int idOperacao, OperacaoTipo tipo, CancellationToken cancellationToken = default)
        => Task.FromResult(OperacoesPadrao.GetValueOrDefault((idOperacao, tipo)));

    public Task<IReadOnlyList<int>> ListarTributosOperacaoAsync(int idOperacao, CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<int>>(TributosOperacao.GetValueOrDefault(idOperacao) ?? []);

    public Task<TributoInfo?> ObterTributoAsync(int idTributo, DateTime dataBase, CancellationToken cancellationToken = default)
        => Task.FromResult(Tributos.GetValueOrDefault(idTributo));

    public Task<ComissionadoPadraoInfo?> ObterComissionadoPadraoAsync(int idCliente, CancellationToken cancellationToken = default)
        => Task.FromResult(ComissionadosPadrao.GetValueOrDefault(idCliente));

    public Task<CondicaoPadraoEntidadeInfo?> ObterCondicaoPagamentoPadraoAsync(int idEntidade, PagarReceberTipo tipo, CancellationToken cancellationToken = default)
        => Task.FromResult(CondicoesPadrao.GetValueOrDefault((idEntidade, tipo == PagarReceberTipo.Pagar ? PagarReceberTipo.Pagar : PagarReceberTipo.Receber)));
}
