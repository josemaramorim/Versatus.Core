using Versatus.Framework.Context;
using Versatus.GestaoFinanceira.Application.Bases;
using Versatus.Framework.Pagination;
using Versatus.GestaoFinanceira.Domain.Documentos;
using Versatus.GestaoFinanceira.Domain.DTOs;
using Versatus.GestaoFinanceira.Domain.Repositories;
using Versatus.SharedKernel.Enums;

namespace Versatus.GestaoFinanceira.Domain.Services;

// Origem: DocumentoParcela.cs (Retornar × 3, RetornarListaMovtoParcela, RetornarLiquidacao) e
// DocumentoParcelaLista.cs (ParcelaMovto, ParcelaBoleto, RetornaDocumentoParcela).
// Cobre: OP-E4-27 · RN-05-001 (matriz-rot.md#E4-parcela). E4-T05a.
public class DocumentoService(IDocumentoRepository repository, IContextoExecucao contexto, ILookupFinanceiroConsulta nomes)
    : IDocumentoService
{
    public async Task<PagedResult<DocumentoListaDto>> ListarPaginadoAsync(FiltroDocumentoDto filtro, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(filtro);

        // Artigo VII.5 — materializa antes de paginar (SQL Server 2008).
        var todos = await repository.ListarAsync(contexto.IdFilial, filtro, cancellationToken);
        var pagina = Paginar(todos, filtro.Page, filtro.Limit, d => d);
        if (pagina.Items.Count == 0)
            return new PagedResult<DocumentoListaDto>([], pagina.Total);

        // E4-T09a1 (DÚVIDA-FD1): nome da entidade e descrição da operação, só para os ids da página.
        var entidades = (await nomes.ObterNomesEntidadesAsync([.. pagina.Items.Select(d => d.IdEntidade).Distinct()], cancellationToken))
            .ToDictionary(x => x.Id, x => x.Descricao);
        var operacoes = (await nomes.ObterDescricoesOperacoesAsync([.. pagina.Items.Select(d => d.IdOperacao).Distinct()], cancellationToken))
            .ToDictionary(x => x.Id, x => x.Descricao);

        return new PagedResult<DocumentoListaDto>([.. pagina.Items.Select(d => new DocumentoListaDto(
            d.IdDocumento, d.IdFilial, d.NumeroDocumento, d.IdEntidade, d.PagarReceber, d.IdSituacao, d.IdOperacao,
            d.DataEmissao, d.Valor, d.ValorParcelado, d.ValorLiquidado, d.ValorCancelado,
            entidades.GetValueOrDefault(d.IdEntidade), operacoes.GetValueOrDefault(d.IdOperacao)))], pagina.Total);
    }

    public async Task<DocumentoDto?> ObterPorIdAsync(int idDocumento, int idFilial, CancellationToken cancellationToken = default)
    {
        var documento = await repository.ObterAsync(idDocumento, idFilial, cancellationToken);
        return documento is null ? null : DocumentoDtoMapper.ParaDto(documento);
    }

    public async Task<DocumentoCompletoDto?> ObterCompletoAsync(int idDocumento, int idFilial, CancellationToken cancellationToken = default)
    {
        var documento = await repository.ObterCompletoAsync(idDocumento, idFilial, cancellationToken);
        return documento is null ? null : DocumentoDtoMapper.ParaCompletoDto(documento);
    }

    public async Task<PagedResult<DocumentoParcelaListaDto>> ListarParcelasPaginadoAsync(FiltroParcelaDto filtro,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(filtro);

        var todas = await repository.ListarParcelasAsync(contexto.IdFilial, filtro, cancellationToken);
        var pagina = Paginar(todas, filtro.Page, filtro.Limit, x => x);
        if (pagina.Items.Count == 0)
            return new PagedResult<DocumentoParcelaListaDto>([], pagina.Total);

        // E4-T09b (DÚVIDA-FC1): sigla do tipo e nome da entidade, só para os ids da página.
        var siglas = (await nomes.ObterSiglasTiposDocumentoAsync([.. pagina.Items.Select(x => x.IdTipoDocumento).Distinct()], cancellationToken))
            .ToDictionary(x => x.Id, x => x.Descricao);
        var entidades = (await nomes.ObterNomesEntidadesAsync([.. pagina.Items.Select(x => x.IdEntidade).Distinct()], cancellationToken))
            .ToDictionary(x => x.Id, x => x.Descricao);

        return new PagedResult<DocumentoParcelaListaDto>([.. pagina.Items.Select(x => new DocumentoParcelaListaDto(
            x.Parcela.IdDocumentoParcela, x.Parcela.IdFilial, x.Parcela.IdDocumento, x.NumeroDocumento, x.IdEntidade, x.PagarReceber,
            x.Parcela.NumeroParcela, x.Parcela.IdSituacao, x.Parcela.IdPortador, x.Parcela.DataVencimento, x.Parcela.Valor,
            x.Parcela.ValorLiquidado, x.Parcela.ValorCancelado, x.Parcela.Boleto,
            x.Parcela.Complemento,
            // CALC-E4-13 — DocumentoParcela.ValorPendente (sem conversão de índice: DÚVIDA-FC3, pendência E11).
            CalculoDocumentoFinanceiro.ValorPendente(x.Parcela.Valor, x.Parcela.ValorLiquidado ?? 0m, x.Parcela.ValorCancelado ?? 0m,
                x.Parcela.ValorRevertido ?? 0m),
            siglas.GetValueOrDefault(x.IdTipoDocumento), entidades.GetValueOrDefault(x.IdEntidade)))], pagina.Total);
    }

    public async Task<DocumentoParcelaDto?> ObterParcelaAsync(int idFilial, int idDocumentoParcela, CancellationToken cancellationToken = default)
    {
        var parcela = await repository.ObterParcelaAsync(idFilial, idDocumentoParcela, cancellationToken);
        return parcela is null ? null : DocumentoDtoMapper.ParaDto(parcela);
    }

    public async Task<DocumentoParcelaDto?> ObterParcelaPorNumeroAsync(int idDocumento, int numeroParcela, int idFilial,
        CancellationToken cancellationToken = default)
    {
        var parcela = await repository.ObterParcelaPorNumeroAsync(idDocumento, numeroParcela, idFilial, cancellationToken);
        return parcela is null ? null : DocumentoDtoMapper.ParaDto(parcela);
    }

    public async Task<IReadOnlyList<DocumentoMovtoDto>> ListarMovimentosDaParcelaAsync(int idFilial, int idDocumentoParcela,
        CancellationToken cancellationToken = default)
        => [.. (await repository.ListarMovimentosDaParcelaAsync(idFilial, idDocumentoParcela, cancellationToken)).Select(DocumentoDtoMapper.ParaDto)];

    public async Task<IReadOnlyList<int>> ListarLiquidacoesDaParcelaAsync(int idFilial, int idDocumentoParcela,
        CancellationToken cancellationToken = default)
    {
        // DocumentoParcela.cs:1566-1586 — só movimentos de origem Liquidacao; sem repetir a liquidação.
        var movimentos = await repository.ListarMovimentosDaParcelaAsync(idFilial, idDocumentoParcela, cancellationToken);
        return [.. movimentos.Where(m => m.IdProcessoOrigem == ProcessoOrigem.Liquidacao).Select(m => m.IdOrigem).Distinct()];
    }

    public Task<bool> PossuiMovimentoAsync(int idDocumento, int idFilial, CancellationToken cancellationToken = default)
        => repository.PossuiMovimentoAsync(idDocumento, idFilial, cancellationToken);

    public Task<bool> PossuiBoletoAsync(int idDocumento, int idFilial, CancellationToken cancellationToken = default)
        => repository.PossuiBoletoAsync(idDocumento, idFilial, cancellationToken);

    private static PagedResult<TDto> Paginar<TOrigem, TDto>(IReadOnlyList<TOrigem> todos, int page, int limit, Func<TOrigem, TDto> mapear)
    {
        var pagina = Math.Max(page, 1);
        var tamanho = Math.Max(limit, 1);
        return new PagedResult<TDto>([.. todos.Skip((pagina - 1) * tamanho).Take(tamanho).Select(mapear)], todos.Count);
    }
}

/// <summary>Entidade → DTO do documento e da parcela.</summary>
public static class DocumentoDtoMapper
{
    public static DocumentoDto ParaDto(Documento d) => new(
        d.IdDocumento, d.IdFilial, d.IdTipoDocumento, d.NumeroDocumento, d.IdOperacao, d.IdSituacao, d.IdCondicaoPagamento,
        d.IdIndiceEconomico, d.DataEmissao, d.Valor, d.ValorLiquidado, d.ValorRevertido, d.ValorParcelado, d.IdEntidade,
        d.PagarReceber, d.IdIndiceConversao, d.ValorConvertido, d.IdProcessoOrigem, d.IdOrigem, d.Historico, d.ValorCancelado,
        d.IdUsuarioLiberacao, d.DataLiberacao, d.HoraLiberacao, d.DocumentoLiberado, d.NumeroCedente, d.IdUsuarioInclusao,
        d.DataInclusao, d.HoraInclusao, d.IdUsuarioAlteracao, d.DataAlteracao, d.HoraAlteracao);

    public static DocumentoCompletoDto ParaCompletoDto(Documento d) => new(
        ParaDto(d),
        [.. d.Parcelas.OrderBy(p => p.NumeroParcela).Select(ParaDto)],
        [.. d.Tributos.OrderBy(t => t.IdTributo).Select(t => new DocumentoTributoDto(t.IdTributo, t.IdClasse, t.BaseCalculo, t.Percentual, t.Valor))],
        [.. d.ItensFinanceiros.OrderBy(i => i.IdDoctoItemFinanceiro).Select(i => new DoctoItemFinanceiroDto(
            i.IdDoctoItemFinanceiro, i.IdItemFinanceiro, i.IdAplicar, i.IdAplicacao, i.Dias, i.Valor, i.AplicarComissao))],
        [.. d.Comissionados.OrderBy(c => c.IdComissionado).Select(c => new DocumentoComissionadoDto(c.IdComissionado, c.Percentual))],
        d.Cartao is null ? null : new DocumentoCartaoDto(d.Cartao.IdBandeiraCartao, d.Cartao.NumeroAutorizacao, d.Cartao.TipoCartao, d.Cartao.Taxa));

    public static DocumentoParcelaDto ParaDto(DocumentoParcela p) => new(
        p.IdDocumentoParcela, p.IdFilial, p.IdDocumento, p.NumeroParcela, p.Ativo, p.IdSituacao, p.TipoRegistro, p.IdPortador,
        p.DataVencimento, p.Valor, p.ValorLiquidado, p.ValorRevertido, p.ValorConvertido, p.DataUltimaLiquidacao,
        p.ItemFinanceiroConvertido, p.ItemFinanceiro, p.AVista, p.IdFormaCobrancaParcela, p.IdCaixaBancoParcela, p.DataCobranca,
        p.HoraCobranca, p.IdCobrador, p.ValorCancelado, p.IdUsuarioAprovacao, p.DataAprovacao, p.HoraAprovacao, p.DocumentoAprovado,
        p.IdBanco, p.NumeroAgencia, p.DigitoAgencia, p.ContaCorrente, p.DigitoConta, p.Favorecido, p.TipoConta, p.CpfCnpjFavorecido,
        p.Complemento, p.IdProgramacaoCobrancaUltimo,
        new BoletoParcelaDto(p.Boleto, p.NossoNumero, p.NossoNumeroDigito, p.CodigoBarras, p.LinhaDigitavel, p.CodigoBarraFormatado,
            p.NossoNumeroFormatado, p.AgenciaCodigoCedenteFormatado, p.NomeArquivoRemessa, p.DataArquivoRemessa, p.HoraArquivoRemessa,
            p.DataProcessamentoBoleto, p.InstrucaoComplementar, p.MensagemErroEnvioEmailBoleto, p.StatusEnvioEmailBoleto,
            p.NossoNumeroSequencial, p.Remessa),
        [.. p.Movimentos.OrderBy(m => m.IdDocumentoMovto).Select(ParaDto)]);

    public static DocumentoMovtoDto ParaDto(DocumentoMovto m) => new(
        m.IdDocumentoMovto, m.IdFilialMovimento, m.IdOperacao, m.TipoMovimento, m.IdIndiceLiquidacao, m.DataMovimento, m.Valor,
        m.ValorMovimento, m.ValorMovimentoConvertido, m.VariacaoCambial, m.ValorConvertido, m.IdPortador, m.IdProcessoOrigem,
        m.IdOrigem, m.IdCobrador, m.IdUsuarioAprovacao, m.DataAprovacao,
        [.. m.ItensFinanceiros.OrderBy(i => i.IdItemFinanceiro).Select(i => new DoctoMovtoItemFinanceiroDto(
            i.IdItemFinanceiro, i.IdAplicar, i.IdAplicacao, i.Dias, i.Valor, i.ValorCalculado, i.ValorOriginal,
            i.ValorCalculadoOriginal, i.AplicarComissao))]);
}
