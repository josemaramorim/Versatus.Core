using Microsoft.EntityFrameworkCore;
using Versatus.AcessoGlobal.Domain.Entities;
using Versatus.AcessoGlobal.Domain.Repositories;
using Versatus.Framework.Context;
using Versatus.Framework.Validation;
using Versatus.GestaoFinanceira.Application.Bases;
using Versatus.GestaoFinanceira.Application.Ports;
using Versatus.GestaoFinanceira.Domain.Documentos;
using Versatus.GestaoFinanceira.Domain.Services;
using Versatus.SharedKernel.Enums;

namespace Versatus.GestaoFinanceira.Infrastructure.Repositories;

// Adapters das portas do documento (Application/Ports/PortasDocumento.cs) — E4-T05b.
// Colunas conferidas via INFORMATION_SCHEMA em 2026-12-23 (só leitura): GLOOPERACAO (IDGLOOPERACAO,
// IDGLOTIPOOPERACAO, DESCRICAO), GLOENTIDADE (IDGLOENTIDADE, CLIENTE, FORNECEDOR, INSTITUICAOFINANCEIRA),
// GLOTIPODOCUMENTO (IDGLOTIPODOCUMENTO, DESCRICAO, SEQUENCIAL, IDDISPONIBILIDADE),
// GLOCONDICAOPAGAMENTO (IDGLOCONDICAOPAGAMENTO, IDDISPONIBILIDADE), GLOCLIENTE (IDGLOCLIENTE,
// ITEMFINANCEIROPADRAO), GLOCONDICAOPAGAMENTO (IDTIPOCONDICAOPAGTO, ALTERAPARCELAS, ALTERANROPARCELA,
// PRIMEIRAPARCELAAVISTA, IDPARCELAARREDONDAMENTO), GLOCONDICAOPAGTOREGRA (IDGLOCONDICAOPAGAMENTOREGRA,
// IDGLOCONDICAOPAGAMENTO, NUMEROPARCELA, DIASLIBERADO, PERCENTUALDIVISAO, PERCENTUALVALORMINIMO), GLOCLIENTEFILIAL (IDGLOCLIENTE, IDGLOFILIAL, IDGLOPORTADOR),
// GLOCONDICAOPAGAMENTO (IDTIPOVENCIMENTO, IDTIPOPARCELAMENTO, IDTIPODIVISAOPARCELAMENTO, DIASPARCELAMENTO,
// QUANTIDADEPARCELA, DIASMINIMOPROXIMOMES, USARMESCOMERCIAL, IDDIASEMANA) e GLOCONDICAOPAGTOREGRA (NUMERODIAS,
// DIAINICIAL, DIAFINAL) conferidas em 2026-12-24 (E4-T07a0),
// GLOOPERACAOMOVIMENTOCARTAO (IDGLOOPERACAO, IDFINITEMFINANCEIRO), FINITEMFINANCEIRO
// (IDFINITEMFINANCEIRO, DESCRICAO, IDCALCULO, PADRAO), FINITEMFINANCEIROOPERACAO
// (IDFINITEMFINANCEIRO, IDGLOOPERACAO), GLOTIPOENUMERADO (IDGLOTIPOENUMERADO, DESCRICAO).
// E4-T07a1 (2026-12-24): GLOENTIDADE (NOME, IDFISICAJURIDICA), GLOENTIDADEFISICA (IDGLOENTIDADE,
// FISICATIPOJURIDICA), GLOENTIDADEJURIDICA (IDGLOENTIDADE, RAZAOSOCIAL), GLOFORMACOBRANCA
// (IDGLOFORMACOBRANCA, IDTIPOFORMACOBRANCA), GLOCONDICAOPAGAMENTO (IDGLOFORMACOBRANCA), GLOUSUARIO (IDGLOUSUARIO, REQUERLIBERACAO), GLOOPERACAOFILIAL
// (IDGLOOPERACAO, IDGLOFILIAL, IDGLOREGRARATEIO), FINMOVIMENTORATEIO (IDORIGEM, IDGLOFILIAL, IDPROCESSOORIGEM —
// rateio do documento = processo 133 sobre a parcela, VWFINDOCUMENTOPARCELARATEIO).
// E4-T07a2 (2026-12-24): GLOOPERACAOPAGAR / GLOOPERACAORECEBER / GLOOPERACAOMOVIMENTOCARTAO (IDGLOOPERACAO,
// IDGLOHISTORICOPADRAO, IDGLOTIPODOCUMENTO), GLOHISTORICOPADRAO (IDGLOHISTORICOPADRAO, TEXTOPADRAO text),
// GLOOPERACAOTRIBUTO (IDGLOOPERACAO, IDGLOTRIBUTO), GLOTRIBUTO (IDGLOTRIBUTO, POSSUIREGRA), GLOTRIBUTOCLASSE
// (IDGLOTRIBUTO, IDGLOFILIAL, IDFINCLASSE), TRBCONFIGURACAOTRIBUTO (IDGLOTRIBUTO, ALIQUOTA numeric(8,4), ATIVO,
// VIGENCIAINICIO, VIGENCIAFIM), GLOCLIENTEFILIAL (IDGLOCOMISSIONADO), GLOCOMISSIONADO (IDGLOCOMISSIONADO,
// IDGLOFILIAL, PERCENTUAL numeric(8,4)), GLOFORNECEDOR (IDGLOFORNECEDOR, IDGLOCONDICAOPAGAMENTO),
// GLOCLIENTEEMPRESA (IDGLOEMPRESA, IDGLOCLIENTE, IDGLOCONDICAOPAGAMENTO).

/// <summary>Data de bloqueio: parâmetro DiasBloqueioDocumentos no escopo do contexto + DataSistema.</summary>
public class DataBloqueioConsulta(IParametroRepository parametroRepository, IContextoExecucao contexto) : IDataBloqueioPorta
{
    public async Task<string?> ValidarAsync(string rotulo, DateTime data, CancellationToken cancellationToken = default)
    {
        var valor = await parametroRepository.GetParametroValorAsync(DataBloqueio.NomeParametro, contexto.IdEmpresa, contexto.IdFilial, cancellationToken);
        var dias = int.TryParse(valor, out var numero) ? numero : 0;
        return DataBloqueio.Validar(rotulo, data, DateTime.Today, dias);
    }
}

/// <summary>Cadastros lidos pelo documento — SQL direto na ReadConnection (MOD-02 não mapeia estas tabelas).</summary>
public class CadastroDocumentoConsulta(GestaoFinanceiraReadDbContext readContext, IContextoExecucao contexto) : ICadastroDocumentoConsulta
{
    public async Task<OperacaoDocumentoInfo?> ObterOperacaoAsync(int idOperacao, CancellationToken cancellationToken = default)
        => (await readContext.Database.SqlQuery<OperacaoDocumentoInfo>($"""
            SELECT IDGLOOPERACAO AS IdOperacao, IDGLOTIPOOPERACAO AS IdTipoOperacao, DESCRICAO AS Descricao
            FROM GLOOPERACAO WHERE IDGLOOPERACAO = {idOperacao}
            """).ToListAsync(cancellationToken)).FirstOrDefault();

    public async Task<EntidadePapeis?> ObterEntidadeAsync(int idEntidade, CancellationToken cancellationToken = default)
    {
        var linha = (await readContext.Database.SqlQuery<EntidadeLinha>($"""
            SELECT CLIENTE AS Cliente, FORNECEDOR AS Fornecedor, INSTITUICAOFINANCEIRA AS InstituicaoFinanceira
            FROM GLOENTIDADE WHERE IDGLOENTIDADE = {idEntidade}
            """).ToListAsync(cancellationToken)).FirstOrDefault();

        return linha is null ? null : new EntidadePapeis(linha.Cliente != 0, linha.Fornecedor != 0, linha.InstituicaoFinanceira != 0);
    }

    public async Task<TipoDocumentoInfo?> ObterTipoDocumentoAsync(int idTipoDocumento, CancellationToken cancellationToken = default)
    {
        var linha = (await readContext.Database.SqlQuery<TipoDocumentoLinha>($"""
            SELECT IDGLOTIPODOCUMENTO AS IdTipoDocumento, DESCRICAO AS Descricao, SEQUENCIAL AS Sequencial, IDDISPONIBILIDADE AS IdDisponibilidade
            FROM GLOTIPODOCUMENTO WHERE IDGLOTIPODOCUMENTO = {idTipoDocumento}
            """).ToListAsync(cancellationToken)).FirstOrDefault();

        return linha is null ? null
            : new TipoDocumentoInfo(linha.IdTipoDocumento, linha.Descricao, linha.Sequencial != 0, (DisponibilidadeTipoDocumento)linha.IdDisponibilidade);
    }

    public async Task<CondicaoPagamentoInfo?> ObterCondicaoPagamentoAsync(int idCondicaoPagamento, CancellationToken cancellationToken = default)
    {
        var linha = (await readContext.Database.SqlQuery<CondicaoLinha>($"""
            SELECT IDGLOCONDICAOPAGAMENTO AS IdCondicaoPagamento, IDDISPONIBILIDADE AS IdDisponibilidade, IDGLOFORMACOBRANCA AS IdFormaCobranca
            FROM GLOCONDICAOPAGAMENTO WHERE IDGLOCONDICAOPAGAMENTO = {idCondicaoPagamento}
            """).ToListAsync(cancellationToken)).FirstOrDefault();

        return linha is null ? null
            : new CondicaoPagamentoInfo(linha.IdCondicaoPagamento, (Disponibilidade?)linha.IdDisponibilidade, linha.IdFormaCobranca);
    }

    public async Task<CondicaoParcelamento?> ObterCondicaoParcelamentoAsync(int idCondicaoPagamento, CancellationToken cancellationToken = default)
    {
        var condicao = (await readContext.Database.SqlQuery<CondicaoParcelamentoLinha>($"""
            SELECT IDGLOCONDICAOPAGAMENTO AS IdCondicaoPagamento, IDTIPOCONDICAOPAGTO AS IdTipoCondicaoPagto,
                   ALTERAPARCELAS AS AlteraParcelas, ALTERANROPARCELA AS AlteraNroParcela,
                   PRIMEIRAPARCELAAVISTA AS PrimeiraParcelaAVista, IDPARCELAARREDONDAMENTO AS IdParcelaArredondamento
            FROM GLOCONDICAOPAGAMENTO WHERE IDGLOCONDICAOPAGAMENTO = {idCondicaoPagamento}
            """).ToListAsync(cancellationToken)).FirstOrDefault();
        if (condicao is null)
            return null;

        var tipo = (CondicaoPagtoTipo?)condicao.IdTipoCondicaoPagto;
        IReadOnlyList<RegraParcelada> parceladas = [];
        if (tipo == CondicaoPagtoTipo.Parcelada)
        {
            // Ordem da lista do legado: a do RetornarLista (chave da tabela) — DÚVIDA-E4-10.
            var regras = await readContext.Database.SqlQuery<RegraLinha>($"""
                SELECT IDGLOCONDICAOPAGAMENTOREGRA AS IdRegra, NUMEROPARCELA AS NumeroParcela, DIASLIBERADO AS DiasLiberado,
                       PERCENTUALDIVISAO AS PercentualDivisao, PERCENTUALVALORMINIMO AS PercentualValorMinimo
                FROM GLOCONDICAOPAGTOREGRA WHERE IDGLOCONDICAOPAGAMENTO = {idCondicaoPagamento}
                """).ToListAsync(cancellationToken);
            parceladas = [.. regras.OrderBy(r => r.IdRegra)
                .Select(r => new RegraParcelada(r.NumeroParcela ?? 0, r.DiasLiberado ?? 0, r.PercentualDivisao ?? 0m, r.PercentualValorMinimo ?? 0m))];
        }

        return new CondicaoParcelamento(condicao.IdCondicaoPagamento, tipo, condicao.AlteraParcelas != 0,
            (condicao.AlteraNroParcela ?? 0) != 0, (condicao.PrimeiraParcelaAVista ?? 0) != 0,
            (ParcelamentoArredondamento?)condicao.IdParcelaArredondamento, parceladas);
    }

    public async Task<CondicaoGeracao?> ObterCondicaoGeracaoAsync(int idCondicaoPagamento, CancellationToken cancellationToken = default)
    {
        var c = (await readContext.Database.SqlQuery<CondicaoGeracaoLinha>($"""
            SELECT IDGLOCONDICAOPAGAMENTO AS IdCondicaoPagamento, IDTIPOCONDICAOPAGTO AS IdTipoCondicaoPagto,
                   IDTIPOVENCIMENTO AS IdTipoVencimento, IDTIPOPARCELAMENTO AS IdTipoParcelamento,
                   IDTIPODIVISAOPARCELAMENTO AS IdTipoDivisaoParcelamento, DIASPARCELAMENTO AS DiasParcelamento,
                   QUANTIDADEPARCELA AS QuantidadeParcela, DIASMINIMOPROXIMOMES AS DiasMinimoProximoMes,
                   USARMESCOMERCIAL AS UsarMesComercial, IDPARCELAARREDONDAMENTO AS IdParcelaArredondamento,
                   IDDIASEMANA AS IdDiaSemana
            FROM GLOCONDICAOPAGAMENTO WHERE IDGLOCONDICAOPAGAMENTO = {idCondicaoPagamento}
            """).ToListAsync(cancellationToken)).FirstOrDefault();
        if (c is null)
            return null;

        var tipo = (CondicaoPagtoTipo?)c.IdTipoCondicaoPagto;
        IReadOnlyList<RegraGeracao> parceladas = [];
        IReadOnlyList<RegraFaixa> faixas = [];
        if (tipo is CondicaoPagtoTipo.Parcelada or CondicaoPagtoTipo.FaixaDias)
        {
            // Ordem da lista do legado: a do RetornarLista (chave da tabela) — DÚVIDA-E4-10.
            var regras = (await readContext.Database.SqlQuery<RegraGeracaoLinha>($"""
                SELECT IDGLOCONDICAOPAGAMENTOREGRA AS IdRegra, NUMERODIAS AS NumeroDias, PERCENTUALDIVISAO AS PercentualDivisao,
                       DIAINICIAL AS DiaInicial, DIAFINAL AS DiaFinal
                FROM GLOCONDICAOPAGTOREGRA WHERE IDGLOCONDICAOPAGAMENTO = {idCondicaoPagamento}
                """).ToListAsync(cancellationToken)).OrderBy(r => r.IdRegra).ToList();

            if (tipo == CondicaoPagtoTipo.Parcelada)
                parceladas = [.. regras.Select(r => new RegraGeracao(r.NumeroDias ?? 0, r.PercentualDivisao ?? 0m))];
            else
                faixas = [.. regras.Select(r => new RegraFaixa(r.DiaInicial ?? 0, r.DiaFinal ?? 0, r.NumeroDias ?? 0))];
        }

        return new CondicaoGeracao(c.IdCondicaoPagamento, tipo, (VencimentoTipo?)c.IdTipoVencimento, (ParcelamentoTipo?)c.IdTipoParcelamento,
            (DivisaoParcelamentoTipo?)c.IdTipoDivisaoParcelamento, c.DiasParcelamento ?? 0, c.QuantidadeParcela ?? 0,
            c.DiasMinimoProximoMes ?? 0, c.UsarMesComercial != 0, (ParcelamentoArredondamento?)c.IdParcelaArredondamento,
            (DiaSemana?)c.IdDiaSemana, parceladas, faixas);
    }

    public async Task<ClienteFinanceiroInfo?> ObterClienteAsync(int idCliente, CancellationToken cancellationToken = default)
    {
        var filial = contexto.IdFilial;
        var linha = (await readContext.Database.SqlQuery<ClienteLinha>($"""
            SELECT C.ITEMFINANCEIROPADRAO AS ItemFinanceiroPadrao, F.IDGLOCLIENTE AS IdClienteFilial, F.IDGLOPORTADOR AS IdPortador
            FROM GLOCLIENTE C
            LEFT JOIN GLOCLIENTEFILIAL F ON F.IDGLOCLIENTE = C.IDGLOCLIENTE AND F.IDGLOFILIAL = {filial}
            WHERE C.IDGLOCLIENTE = {idCliente}
            """).ToListAsync(cancellationToken)).FirstOrDefault();

        return linha is null ? null
            : new ClienteFinanceiroInfo((linha.ItemFinanceiroPadrao ?? 0) != 0, linha.IdClienteFilial is not null, linha.IdPortador);
    }

    public async Task<ItemFinanceiroInfo?> ObterItemTaxaCartaoAsync(int idOperacao, CancellationToken cancellationToken = default)
        => (await readContext.Database.SqlQuery<ItemLinha>($"""
            SELECT I.IDFINITEMFINANCEIRO AS IdItemFinanceiro, I.DESCRICAO AS Descricao, I.IDCALCULO AS IdCalculo,
                   I.IDAPLICAR AS IdAplicar, I.IDAPLICACAO AS IdAplicacao, I.DIAS AS Dias, I.VALOR AS Valor, I.APLICARCOMISSAO AS AplicarComissao
            FROM GLOOPERACAOMOVIMENTOCARTAO O
            INNER JOIN FINITEMFINANCEIRO I ON I.IDFINITEMFINANCEIRO = O.IDFINITEMFINANCEIRO
            WHERE O.IDGLOOPERACAO = {idOperacao}
            """).ToListAsync(cancellationToken)).Select(Item).FirstOrDefault();

    public async Task<ItemFinanceiroInfo?> ObterItemFinanceiroAsync(int idItemFinanceiro, CancellationToken cancellationToken = default)
        => (await readContext.Database.SqlQuery<ItemLinha>($"""
            SELECT IDFINITEMFINANCEIRO AS IdItemFinanceiro, DESCRICAO AS Descricao, IDCALCULO AS IdCalculo,
                   IDAPLICAR AS IdAplicar, IDAPLICACAO AS IdAplicacao, DIAS AS Dias, VALOR AS Valor, APLICARCOMISSAO AS AplicarComissao
            FROM FINITEMFINANCEIRO WHERE IDFINITEMFINANCEIRO = {idItemFinanceiro}
            """).ToListAsync(cancellationToken)).Select(Item).FirstOrDefault();

    public async Task<IReadOnlyList<int>> ListarOperacoesDoItemAsync(int idItemFinanceiro, CancellationToken cancellationToken = default)
        => await readContext.Database.SqlQuery<int>($"""
            SELECT IDGLOOPERACAO AS Value FROM FINITEMFINANCEIROOPERACAO WHERE IDFINITEMFINANCEIRO = {idItemFinanceiro}
            """).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<ItemFinanceiroInfo>> ListarItensFinanceirosPadraoAsync(CancellationToken cancellationToken = default)
        => [.. (await readContext.Database.SqlQuery<ItemLinha>($"""
            SELECT IDFINITEMFINANCEIRO AS IdItemFinanceiro, DESCRICAO AS Descricao, IDCALCULO AS IdCalculo,
                   IDAPLICAR AS IdAplicar, IDAPLICACAO AS IdAplicacao, DIAS AS Dias, VALOR AS Valor, APLICARCOMISSAO AS AplicarComissao
            FROM FINITEMFINANCEIRO WHERE PADRAO = 1
            """).ToListAsync(cancellationToken)).OrderBy(l => l.IdItemFinanceiro).Select(Item)];

    public async Task<string?> ObterRotuloEnumeradoAsync(int idEnumerado, CancellationToken cancellationToken = default)
        => (await readContext.Database.SqlQuery<string>($"""
            SELECT DESCRICAO AS Value FROM GLOTIPOENUMERADO WHERE IDGLOTIPOENUMERADO = {idEnumerado}
            """).ToListAsync(cancellationToken)).FirstOrDefault();

    public async Task<EntidadeHistoricoInfo?> ObterEntidadeHistoricoAsync(int idEntidade, CancellationToken cancellationToken = default)
    {
        var linha = (await readContext.Database.SqlQuery<EntidadeHistoricoLinha>($"""
            SELECT E.NOME AS Nome, E.IDFISICAJURIDICA AS IdFisicaJuridica, F.FISICATIPOJURIDICA AS FisicaTipoJuridica, J.RAZAOSOCIAL AS RazaoSocial
            FROM GLOENTIDADE E
            LEFT JOIN GLOENTIDADEFISICA F ON F.IDGLOENTIDADE = E.IDGLOENTIDADE
            LEFT JOIN GLOENTIDADEJURIDICA J ON J.IDGLOENTIDADE = E.IDGLOENTIDADE
            WHERE E.IDGLOENTIDADE = {idEntidade}
            """).ToListAsync(cancellationToken)).FirstOrDefault();

        if (linha is null)
            return null;

        var juridica = linha.IdFisicaJuridica == EntidadeJuridica;
        return new EntidadeHistoricoInfo(linha.Nome, juridica, !juridica && (linha.FisicaTipoJuridica ?? 0) != 0, linha.RazaoSocial);
    }

    public async Task<FormaCobrancaTipo?> ObterTipoFormaCobrancaAsync(int idFormaCobranca, CancellationToken cancellationToken = default)
    {
        var tipo = (await readContext.Database.SqlQuery<int>($"""
            SELECT IDTIPOFORMACOBRANCA AS Value FROM GLOFORMACOBRANCA WHERE IDGLOFORMACOBRANCA = {idFormaCobranca}
            """).ToListAsync(cancellationToken)).Cast<int?>().FirstOrDefault();
        return tipo is null ? null : (FormaCobrancaTipo)tipo.Value;
    }

    public async Task<bool?> UsuarioRequerLiberacaoAsync(int idUsuario, CancellationToken cancellationToken = default)
    {
        var valor = (await readContext.Database.SqlQuery<short>($"""
            SELECT REQUERLIBERACAO AS Value FROM GLOUSUARIO WHERE IDGLOUSUARIO = {idUsuario}
            """).ToListAsync(cancellationToken)).Cast<short?>().FirstOrDefault();
        return valor is null ? null : valor.Value != 0;
    }

    public async Task<OperacaoPadraoInfo?> ObterOperacaoPadraoAsync(int idOperacao, OperacaoTipo tipo, CancellationToken cancellationToken = default)
    {
        // A tabela do OperacaoPadrao depende do tipo (Operacao.OperacaoPadrao); só os três tipos do documento.
        var linhas = tipo switch
        {
            OperacaoTipo.Pagar => readContext.Database.SqlQuery<OperacaoPadraoLinha>($"""
                SELECT O.IDGLOHISTORICOPADRAO AS IdHistoricoPadrao, H.TEXTOPADRAO AS TextoHistoricoPadrao,
                       O.IDGLOTIPODOCUMENTO AS IdTipoDocumento, CAST(NULL AS int) AS IdItemFinanceiro
                FROM GLOOPERACAOPAGAR O
                LEFT JOIN GLOHISTORICOPADRAO H ON H.IDGLOHISTORICOPADRAO = O.IDGLOHISTORICOPADRAO
                WHERE O.IDGLOOPERACAO = {idOperacao}
                """),
            OperacaoTipo.Receber => readContext.Database.SqlQuery<OperacaoPadraoLinha>($"""
                SELECT O.IDGLOHISTORICOPADRAO AS IdHistoricoPadrao, H.TEXTOPADRAO AS TextoHistoricoPadrao,
                       O.IDGLOTIPODOCUMENTO AS IdTipoDocumento, CAST(NULL AS int) AS IdItemFinanceiro
                FROM GLOOPERACAORECEBER O
                LEFT JOIN GLOHISTORICOPADRAO H ON H.IDGLOHISTORICOPADRAO = O.IDGLOHISTORICOPADRAO
                WHERE O.IDGLOOPERACAO = {idOperacao}
                """),
            OperacaoTipo.MovimentoCartao => readContext.Database.SqlQuery<OperacaoPadraoLinha>($"""
                SELECT O.IDGLOHISTORICOPADRAO AS IdHistoricoPadrao, H.TEXTOPADRAO AS TextoHistoricoPadrao,
                       O.IDGLOTIPODOCUMENTO AS IdTipoDocumento, O.IDFINITEMFINANCEIRO AS IdItemFinanceiro
                FROM GLOOPERACAOMOVIMENTOCARTAO O
                LEFT JOIN GLOHISTORICOPADRAO H ON H.IDGLOHISTORICOPADRAO = O.IDGLOHISTORICOPADRAO
                WHERE O.IDGLOOPERACAO = {idOperacao}
                """),
            _ => null,
        };

        if (linhas is null)
            return null;

        var l = (await linhas.ToListAsync(cancellationToken)).FirstOrDefault();
        return l is null ? null : new OperacaoPadraoInfo(l.IdHistoricoPadrao, l.TextoHistoricoPadrao, l.IdTipoDocumento, l.IdItemFinanceiro);
    }

    public async Task<IReadOnlyList<int>> ListarTributosOperacaoAsync(int idOperacao, CancellationToken cancellationToken = default)
        => [.. (await readContext.Database.SqlQuery<int>($"""
            SELECT IDGLOTRIBUTO AS Value FROM GLOOPERACAOTRIBUTO WHERE IDGLOOPERACAO = {idOperacao}
            """).ToListAsync(cancellationToken)).Order()];

    public async Task<TributoInfo?> ObterTributoAsync(int idTributo, DateTime dataBase, CancellationToken cancellationToken = default)
    {
        var filial = contexto.IdFilial;
        var data = dataBase.Date;
        // Vigencia.RetornarVigencia: VigenciaInicio <= data e (VigenciaFim >= data ou nula), Ativo; o 1º da lista.
        var l = (await readContext.Database.SqlQuery<TributoLinha>($"""
            SELECT T.IDGLOTRIBUTO AS IdTributo, T.POSSUIREGRA AS PossuiRegra, C.IDFINCLASSE AS IdClasse,
                   (SELECT TOP 1 V.ALIQUOTA FROM TRBCONFIGURACAOTRIBUTO V
                    WHERE V.IDGLOTRIBUTO = T.IDGLOTRIBUTO AND V.ATIVO = 1 AND V.VIGENCIAINICIO <= {data}
                      AND (V.VIGENCIAFIM >= {data} OR V.VIGENCIAFIM IS NULL)
                    ORDER BY V.IDTRBCONFIGURACAOTRIBUTO) AS Aliquota
            FROM GLOTRIBUTO T
            LEFT JOIN GLOTRIBUTOCLASSE C ON C.IDGLOTRIBUTO = T.IDGLOTRIBUTO AND C.IDGLOFILIAL = {filial}
            WHERE T.IDGLOTRIBUTO = {idTributo}
            """).ToListAsync(cancellationToken)).FirstOrDefault();

        return l is null ? null : new TributoInfo(l.IdTributo, l.PossuiRegra != 0, l.IdClasse, l.Aliquota);
    }

    public async Task<ComissionadoPadraoInfo?> ObterComissionadoPadraoAsync(int idCliente, CancellationToken cancellationToken = default)
    {
        var filial = contexto.IdFilial;
        var l = (await readContext.Database.SqlQuery<ComissionadoLinha>($"""
            SELECT C.IDGLOCOMISSIONADO AS IdComissionado, C.PERCENTUAL AS Percentual
            FROM GLOCLIENTEFILIAL F
            INNER JOIN GLOCOMISSIONADO C ON C.IDGLOCOMISSIONADO = F.IDGLOCOMISSIONADO AND C.IDGLOFILIAL = {filial}
            WHERE F.IDGLOCLIENTE = {idCliente} AND F.IDGLOFILIAL = {filial}
            """).ToListAsync(cancellationToken)).FirstOrDefault();

        return l is null ? null : new ComissionadoPadraoInfo(l.IdComissionado, l.Percentual);
    }

    public async Task<CondicaoPadraoEntidadeInfo?> ObterCondicaoPagamentoPadraoAsync(int idEntidade, PagarReceberTipo tipo,
        CancellationToken cancellationToken = default)
    {
        var empresa = contexto.IdEmpresa;
        var linhas = tipo == PagarReceberTipo.Pagar
            ? readContext.Database.SqlQuery<CondicaoPadraoLinha>($"""
                SELECT IDGLOCONDICAOPAGAMENTO AS IdCondicaoPagamento FROM GLOFORNECEDOR WHERE IDGLOFORNECEDOR = {idEntidade}
                """)
            : readContext.Database.SqlQuery<CondicaoPadraoLinha>($"""
                SELECT IDGLOCONDICAOPAGAMENTO AS IdCondicaoPagamento FROM GLOCLIENTEEMPRESA
                WHERE IDGLOCLIENTE = {idEntidade} AND IDGLOEMPRESA = {empresa}
                """);

        var l = (await linhas.ToListAsync(cancellationToken)).FirstOrDefault();
        return l is null ? null : new CondicaoPadraoEntidadeInfo(l.IdCondicaoPagamento);
    }

    /// <summary>EntidadeFisicaJuridica.Juridica (geral/tipoenumerado.cs:21).</summary>
    private const int EntidadeJuridica = 3;

    private static ItemFinanceiroInfo Item(ItemLinha l) => new(l.IdItemFinanceiro, l.Descricao, (CalculoItemFinanceiro)l.IdCalculo,
        (ItemFinanceiroAplicar)l.IdAplicar, (ItemFinanceiroAplicacao)l.IdAplicacao, l.Dias, l.Valor,
        l.AplicarComissao is null ? null : l.AplicarComissao != 0);

    private sealed record EntidadeLinha(short Cliente, short Fornecedor, short InstituicaoFinanceira);
    private sealed record TipoDocumentoLinha(int IdTipoDocumento, string Descricao, short Sequencial, int IdDisponibilidade);
    private sealed record CondicaoLinha(int IdCondicaoPagamento, int? IdDisponibilidade, int? IdFormaCobranca);
    private sealed record CondicaoParcelamentoLinha(int IdCondicaoPagamento, int? IdTipoCondicaoPagto, short AlteraParcelas,
        short? AlteraNroParcela, short? PrimeiraParcelaAVista, int? IdParcelaArredondamento);
    private sealed record RegraLinha(int IdRegra, int? NumeroParcela, int? DiasLiberado, decimal? PercentualDivisao, decimal? PercentualValorMinimo);
    private sealed record CondicaoGeracaoLinha(int IdCondicaoPagamento, int? IdTipoCondicaoPagto, int? IdTipoVencimento,
        int? IdTipoParcelamento, int? IdTipoDivisaoParcelamento, int? DiasParcelamento, int? QuantidadeParcela,
        int? DiasMinimoProximoMes, short UsarMesComercial, int? IdParcelaArredondamento, int? IdDiaSemana);
    private sealed record RegraGeracaoLinha(int IdRegra, int? NumeroDias, decimal? PercentualDivisao, int? DiaInicial, int? DiaFinal);
    private sealed record ClienteLinha(short? ItemFinanceiroPadrao, int? IdClienteFilial, int? IdPortador);
    private sealed record EntidadeHistoricoLinha(string Nome, int IdFisicaJuridica, short? FisicaTipoJuridica, string? RazaoSocial);
    private sealed record OperacaoPadraoLinha(int? IdHistoricoPadrao, string? TextoHistoricoPadrao, int? IdTipoDocumento, int? IdItemFinanceiro);
    private sealed record TributoLinha(int IdTributo, short PossuiRegra, int? IdClasse, decimal? Aliquota);
    private sealed record ComissionadoLinha(int IdComissionado, decimal? Percentual);
    private sealed record CondicaoPadraoLinha(int? IdCondicaoPagamento);
    private sealed record ItemLinha(int IdItemFinanceiro, string Descricao, int IdCalculo, int IdAplicar, int IdAplicacao, int? Dias, decimal? Valor, short? AplicarComissao);
}

/// <summary>
/// Pendente até o rateio do MOD-02 migrar: com o parâmetro UsaClasse ligado e tributos no documento,
/// as regras de classe do tributo (VAL-E4-13/16) não podem ser verificadas e o documento é recusado.
/// Sem UsaClasse o legado não aplica nenhuma das duas.
/// </summary>
public class RateioTributoPendente(IParametroRepository parametroRepository, IContextoExecucao contexto) : IRateioTributoPorta
{
    public const string NomeParametro = "UsaClasse";
    public const string Mensagem = "A validação da classe dos tributos no rateio por classe (parâmetro UsaClasse) depende do rateio do MOD-02, ainda não migrado.";

    public async Task<ValidationResult> ValidarClassesAsync(Documento documento, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(documento);
        if (documento.Tributos.Count == 0)
            return ValidationResult.Ok();

        var valor = await parametroRepository.GetParametroValorAsync(NomeParametro, contexto.IdEmpresa, contexto.IdFilial, cancellationToken);
        return bool.TryParse(valor, out var usaClasse) && usaClasse
            ? ValidationResult.Fail(new ValidationError("Tributos", Mensagem))
            : ValidationResult.Ok();
    }
}

/// <summary>
/// Pendente até a comissão do MOD-02 migrar: alterar o percentual de um comissionado de documento já
/// gravado exige saber se a comissão foi fechada (VAL-E4-24) — o documento é recusado.
/// Comissionado novo (documento ainda não gravado) não tem comissão: o legado devolve "não fechada".
/// </summary>
public class ComissaoDocumentoPendente : IComissaoDocumentoPorta
{
    public const string Mensagem = "A alteração do percentual do comissionado exige verificar se a comissão já foi fechada, o que depende da comissão do MOD-02, ainda não migrada.";

    public Task<ValidationResult> ValidarAlteracaoPercentualAsync(Documento documento, DocumentoComissionado comissionado, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(documento);
        ArgumentNullException.ThrowIfNull(comissionado);

        // ComissaoFechada:258 — sem comissionado ou sem documento gravado → false.
        return Task.FromResult(comissionado.IdComissionado == 0 || documento.IdDocumento == 0
            ? ValidationResult.Ok()
            : ValidationResult.Fail(new ValidationError("Percentual", Mensagem)));
    }
}

/// <summary>
/// Pendente até o rateio do MOD-02 migrar (CLR-01; decisão do usuário 2026-12-24). Na inclusão o legado
/// gera o rateio pela regra da operação na filial (Documento.ValidarOperacao:1058, só documento novo); na
/// alteração regrava o rateio já existente das parcelas (PersistirRateioDocumento). Sem regra e sem rateio
/// gravado o rateio fica vazio e o documento grava normalmente.
/// </summary>
public class RateioDocumentoPendente(GestaoFinanceiraReadDbContext readContext, IContextoExecucao contexto) : IRateioDocumentoPorta
{
    public const string MensagemRegra = "A operação {0} tem regra de rateio: gerar o rateio do documento depende do rateio do MOD-02, ainda não migrado.";
    public const string MensagemRateioGravado = "O documento tem rateio gravado: regravar o rateio depende do rateio do MOD-02, ainda não migrado.";
    public const string MensagemExclusao = "O documento tem rateio gravado: excluir o rateio depende do rateio do MOD-02, ainda não migrado.";
    public const string MensagemCancelamento = "O documento tem rateio gravado: cancelar o rateio depende do rateio do MOD-02, ainda não migrado.";
    public const string MensagemManutencao = "Regravar o rateio do documento na manutenção depende do rateio do MOD-02, ainda não migrado.";

    public async Task<ValidationResult> ValidarGravacaoAsync(Documento documento, Documento? persistido, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(documento);
        var filial = contexto.IdFilial;

        if (persistido is null)
        {
            var idOperacao = documento.IdOperacao;
            var regras = await readContext.Database.SqlQuery<int>($"""
                SELECT COUNT(*) AS Value FROM GLOOPERACAOFILIAL
                WHERE IDGLOOPERACAO = {idOperacao} AND IDGLOFILIAL = {filial} AND IDGLOREGRARATEIO IS NOT NULL
                """).ToListAsync(cancellationToken);
            return regras.FirstOrDefault() > 0
                ? ValidationResult.Fail(new ValidationError("IdOperacao", string.Format(MensagemRegra, idOperacao)))
                : ValidationResult.Ok();
        }

        return await RecusarSeTemRateioAsync(persistido, MensagemRateioGravado, cancellationToken);
    }

    public Task<ValidationResult> ValidarExclusaoAsync(Documento persistido, CancellationToken cancellationToken = default)
        => RecusarSeTemRateioAsync(persistido, MensagemExclusao, cancellationToken);

    public Task<ValidationResult> ValidarCancelamentoAsync(Documento persistido, CancellationToken cancellationToken = default)
        => RecusarSeTemRateioAsync(persistido, MensagemCancelamento, cancellationToken);

    /// <summary>Só é chamada quando a manutenção traz rateio: até o MOD-02, sempre recusa.</summary>
    public Task<ValidationResult> ValidarManutencaoAsync(Documento persistido, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(persistido);
        return Task.FromResult(ValidationResult.Fail(new ValidationError("Rateio", MensagemManutencao)));
    }

    /// <summary>Rateio gravado das parcelas do documento (FINMOVIMENTORATEIO, processo DocumentoParcela = 133).</summary>
    private async Task<ValidationResult> RecusarSeTemRateioAsync(Documento persistido, string mensagem, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(persistido);
        var filial = contexto.IdFilial;
        var idDocumento = persistido.IdDocumento;
        var rateios = await readContext.Database.SqlQuery<int>($"""
            SELECT COUNT(*) AS Value FROM FINMOVIMENTORATEIO R
            INNER JOIN FINDOCUMENTOPARCELA P ON P.IDFINDOCUMENTOPARCELA = R.IDORIGEM AND P.IDGLOFILIAL = R.IDGLOFILIAL
            WHERE R.IDPROCESSOORIGEM = 133 AND P.IDFINDOCUMENTO = {idDocumento} AND P.IDGLOFILIAL = {filial}
            """).ToListAsync(cancellationToken);
        return rateios.FirstOrDefault() > 0
            ? ValidationResult.Fail(new ValidationError("Rateio", mensagem))
            : ValidationResult.Ok();
    }
}

/// <summary>
/// Pendente até a comissão do MOD-02 migrar (decisão do usuário 2026-12-24). A comissão só se aplica ao
/// documento em aberto, a receber e de origem Documento (Documento.ValidarComissao:291-303), e sem
/// comissionado o CalculoComissao não faz nada (PersistirComissaoFinanceiro:128) — fora disso grava normalmente.
/// </summary>
public class ComissaoGravacaoPendente : IComissaoGravacaoPorta
{
    public const string Mensagem = "O documento tem comissionado: gerar a comissão depende da comissão do MOD-02, ainda não migrada.";
    public const string MensagemExclusao = "O documento tem comissionado: excluir a comissão depende da comissão do MOD-02, ainda não migrada.";
    public const string MensagemCancelamento = "O documento tem comissionado: cancelar a comissão depende da comissão do MOD-02, ainda não migrada.";

    /// <summary>ExecutarExcluir:447-451 — SetComissao(Excluir) só no documento a receber.</summary>
    public Task<ValidationResult> ValidarExclusaoAsync(Documento persistido, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(persistido);
        return Task.FromResult(persistido.PagarReceber == PagarReceberTipo.Receber && persistido.Comissionados.Count > 0
            ? ValidationResult.Fail(new ValidationError("Comissionados", MensagemExclusao))
            : ValidationResult.Ok());
    }

    /// <summary>AtualizarComissaoCancelada:2764 — não roda no documento a pagar.</summary>
    public Task<ValidationResult> ValidarCancelamentoAsync(Documento persistido, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(persistido);
        return Task.FromResult(persistido.PagarReceber != PagarReceberTipo.Pagar && persistido.Comissionados.Count > 0
            ? ValidationResult.Fail(new ValidationError("Comissionados", MensagemCancelamento))
            : ValidationResult.Ok());
    }

    public Task<ValidationResult> ValidarGravacaoAsync(Documento documento, Documento? persistido, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(documento);

        var aplica = documento.IdSituacao == SituacaoDocumento.Aberto
            && documento.PagarReceber == PagarReceberTipo.Receber
            && documento.IdProcessoOrigem == ProcessoOrigem.Documento;
        var temComissionado = documento.Comissionados.Count > 0 || (persistido?.Comissionados.Count ?? 0) > 0;

        return Task.FromResult(aplica && temComissionado
            ? ValidationResult.Fail(new ValidationError("Comissionados", Mensagem))
            : ValidationResult.Ok());
    }
}

/// <summary>
/// FDocumentoManutencao.PersitirDocumentoParcela:194-204 — IDocumentoParcelaImage.Remove da imagem da parcela
/// (a PK garante no máximo uma linha). Usa o contexto de escrita, dentro da transação do handler.
/// </summary>
public class ImagemBoletoParcelaSql(GestaoFinanceiraDbContext context) : IImagemBoletoParcelaPorta
{
    public async Task ExcluirAsync(int idDocumentoParcela, int idFilial, CancellationToken cancellationToken = default)
        => await context.Database.ExecuteSqlAsync(
            $"DELETE FROM FINDOCUMENTOPARCELAIMAGEM WHERE IDFINDOCUMENTOPARCELA = {idDocumentoParcela} AND IDGLOFILIAL = {idFilial}",
            cancellationToken);
}
