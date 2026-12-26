using Microsoft.EntityFrameworkCore;
using Versatus.Framework.Context;
using Versatus.GestaoFinanceira.Application.Bases;
using Versatus.GestaoFinanceira.Application.Ports;
using Versatus.SharedKernel.Enums;

namespace Versatus.GestaoFinanceira.Infrastructure.Repositories;

// Adapter SQL só leitura da porta das formas de pagamento de movimento (E5-T04c1). Tabelas do MOD-02 lidas por
// referência: GLOFORMAPAGAMENTO, GLOFORMAPAGAMENTOFILIAL, GLOINSTITUICAOFINANCEIRAFILIAL, VWLCAIXABANCOUSUARIO,
// GLOENTIDADESALDO, GLOBANDEIRACARTAO, GLOBANCO; e FINCONTABANCARIA (E3) para a existência da conta. Validação do
// cartão (E5-T04c2): GLOREGRACARTAO(+VIGENCIA, +VIGENCIATAXA, +VIGENCIATAXABANDEIRA) e GLOCONDICAOPAGAMENTO.
public class FormaPagamentoCadastroConsulta(GestaoFinanceiraReadDbContext readContext, IContextoExecucao contexto) : IFormaPagamentoCadastroConsulta
{
    private sealed record FormaLinha(int IdFormaPagamento, string? Descricao, int IdTipo, short? Ativo, short? UsaIntegracao,
        short? ReceberDadosFilial, int? IdIndicador);

    private sealed record FormaFilialLinha(int? IdRegraCartao, int? IdInstituicaoFinanceiraSped, int? IdContaBancaria, short GerarControleCartao);

    private sealed record InstituicaoFilialLinha(int? IdContaBancaria, int Contas);

    private sealed record SaldoLinha(decimal? SaldoAnterior, decimal? TotalCredito, decimal? TotalDebito);

    public async Task<FormaPagamentoInfo?> ObterFormaPagamentoAsync(int idFormaPagamento, CancellationToken cancellationToken = default)
        => Converter((await readContext.Database.SqlQuery<FormaLinha>($"""
            SELECT IDGLOFORMAPAGAMENTO AS IdFormaPagamento, DESCRICAO AS Descricao, IDTIPOFORMAPAGAMENTO AS IdTipo, ATIVO AS Ativo,
                   USAINTEGRACAOELETRONICA AS UsaIntegracao, RECEBERDADOSFILIAL AS ReceberDadosFilial,
                   IDINDICADORPARCELACARTAOCREDITO AS IdIndicador
            FROM GLOFORMAPAGAMENTO WHERE IDGLOFORMAPAGAMENTO = {idFormaPagamento}
            """).ToListAsync(cancellationToken)).FirstOrDefault());

    public async Task<FormaPagamentoInfo?> ObterFormaPagamentoDoTipoAsync(FormaPagtoTipo tipo, CancellationToken cancellationToken = default)
    {
        var idTipo = (int)tipo;
        return Converter((await readContext.Database.SqlQuery<FormaLinha>($"""
            SELECT TOP 1 IDGLOFORMAPAGAMENTO AS IdFormaPagamento, DESCRICAO AS Descricao, IDTIPOFORMAPAGAMENTO AS IdTipo, ATIVO AS Ativo,
                   USAINTEGRACAOELETRONICA AS UsaIntegracao, RECEBERDADOSFILIAL AS ReceberDadosFilial,
                   IDINDICADORPARCELACARTAOCREDITO AS IdIndicador
            FROM GLOFORMAPAGAMENTO WHERE IDTIPOFORMAPAGAMENTO = {idTipo}
            ORDER BY IDGLOFORMAPAGAMENTO
            """).ToListAsync(cancellationToken)).FirstOrDefault());
    }

    public async Task<FormaPagamentoFilialInfo?> ObterFormaPagamentoFilialAsync(int idFormaPagamento, CancellationToken cancellationToken = default)
    {
        int filial = contexto.IdFilial, empresa = contexto.IdEmpresa;
        var l = (await readContext.Database.SqlQuery<FormaFilialLinha>($"""
            SELECT TOP 1 IDGLOREGRACARTAO AS IdRegraCartao, IDGLOINSTITUICAOFINANCEIRASPED AS IdInstituicaoFinanceiraSped,
                   IDFINCAIXABANCO AS IdContaBancaria, GERARCONTROLECARTAO AS GerarControleCartao
            FROM GLOFORMAPAGAMENTOFILIAL
            WHERE IDGLOFORMAPAGAMENTO = {idFormaPagamento} AND IDGLOFILIAL = {filial} AND IDGLOEMPRESA = {empresa}
            """).ToListAsync(cancellationToken)).FirstOrDefault();
        return l is null ? null : new FormaPagamentoFilialInfo(l.IdRegraCartao, l.IdInstituicaoFinanceiraSped, l.IdContaBancaria, l.GerarControleCartao != 0);
    }

    public async Task<InstituicaoFinanceiraFilialInfo?> ObterInstituicaoFinanceiraFilialAsync(int idInstituicaoFinanceira, CancellationToken cancellationToken = default)
    {
        var filial = contexto.IdFilial;
        var l = (await readContext.Database.SqlQuery<InstituicaoFilialLinha>($"""
            SELECT I.IDFINCAIXABANCO AS IdContaBancaria,
                   (SELECT COUNT(*) FROM FINCONTABANCARIA C WHERE C.IDFINCAIXABANCO = I.IDFINCAIXABANCO AND C.IDGLOFILIAL = I.IDGLOFILIAL) AS Contas
            FROM GLOINSTITUICAOFINANCEIRAFILIAL I
            WHERE I.IDGLOINSTITUICAOFINANCEIRA = {idInstituicaoFinanceira} AND I.IDGLOFILIAL = {filial}
            """).ToListAsync(cancellationToken)).FirstOrDefault();
        return l is null ? null : new InstituicaoFinanceiraFilialInfo(l.IdContaBancaria, l.Contas > 0);
    }

    public async Task<IReadOnlyList<int>> ListarCaixasBancoVinculadosUsuarioAsync(int idTipoConta, CancellationToken cancellationToken = default)
    {
        var filial = contexto.IdFilial;
        var usuarioLogado = $"%|{contexto.IdUsuario}|%";
        return await readContext.Database.SqlQuery<int>($"""
            SELECT VWLCAIXABANCOUSUARIO.IDFINCAIXABANCO AS Value
            FROM VWLCAIXABANCOUSUARIO
            WHERE VWLCAIXABANCOUSUARIO.IDGLOFILIAL = {filial} AND VWLCAIXABANCOUSUARIO.IDTIPOCONTA = {idTipoConta}
              AND USUARIO LIKE {usuarioLogado}
            """).ToListAsync(cancellationToken);
    }

    public async Task<decimal> ObterSaldoAtualEntidadeAsync(int idEntidade, int idTipoEntidade, DateTime dataSistema, CancellationToken cancellationToken = default)
    {
        var filial = contexto.IdFilial;
        var data = dataSistema.Date;
        var l = (await readContext.Database.SqlQuery<SaldoLinha>($"""
            SELECT TOP 1 SALDOANTERIOR AS SaldoAnterior, TOTALCREDITO AS TotalCredito, TOTALDEBITO AS TotalDebito
            FROM GLOENTIDADESALDO
            WHERE IDGLOFILIAL = {filial} AND IDGLOENTIDADE = {idEntidade} AND IDTIPOENTIDADE = {idTipoEntidade} AND DATAMOVTO <= {data}
            ORDER BY DATAMOVTO DESC
            """).ToListAsync(cancellationToken)).FirstOrDefault();
        if (l is null)
            return 0m;

        // Colunas numeric anuláveis lidas pelo double do legado: NULL = 0.
        var saldo = ((l.SaldoAnterior ?? 0m) + (l.TotalCredito ?? 0m)) - (l.TotalDebito ?? 0m);
        return ArredondamentoFinanceiro.Arredondar(saldo, 2);
    }

    public async Task<string?> ObterDescricaoBandeiraCartaoAsync(int idBandeiraCartao, CancellationToken cancellationToken = default)
        => (await readContext.Database.SqlQuery<string>($"""
            SELECT DESCRICAO AS Value FROM GLOBANDEIRACARTAO WHERE IDGLOBANDEIRACARTAO = {idBandeiraCartao}
            """).ToListAsync(cancellationToken)).FirstOrDefault();

    public async Task<string?> ObterDescricaoBancoAsync(int idBanco, CancellationToken cancellationToken = default)
        => (await readContext.Database.SqlQuery<string>($"""
            SELECT DESCRICAO AS Value FROM GLOBANCO WHERE IDGLOBANCO = {idBanco}
            """).ToListAsync(cancellationToken)).FirstOrDefault();

    private sealed record RegraLinha(int IdRegraCartao, string? Descricao, short UsaTaxaCartao);

    private sealed record TaxaLinha(int IdRegraCartaoVigenciaTaxa, int NumeroParcela, int IdOperador, decimal Taxa, short UsaTaxaBandeira);

    private sealed record CondicaoLinha(int IdCondicaoPagamento, string? Descricao, int? IdTipo, int? IdDisponibilidade, short? AlteraParcelas);

    public async Task<RegraCartaoInfo?> ObterRegraCartaoAsync(int idRegraCartao, CancellationToken cancellationToken = default)
    {
        var l = (await readContext.Database.SqlQuery<RegraLinha>($"""
            SELECT IDGLOREGRACARTAO AS IdRegraCartao, DESCRICAO AS Descricao, USATAXACARTAO AS UsaTaxaCartao
            FROM GLOREGRACARTAO WHERE IDGLOREGRACARTAO = {idRegraCartao}
            """).ToListAsync(cancellationToken)).FirstOrDefault();
        return l is null ? null : new RegraCartaoInfo(l.IdRegraCartao, l.Descricao ?? string.Empty, l.UsaTaxaCartao != 0);
    }

    public async Task<IReadOnlyList<RegraCartaoTaxaInfo>?> ListarTaxasVigentesRegraCartaoAsync(int idRegraCartao, DateTime dataBase,
        CancellationToken cancellationToken = default)
    {
        // Vigencia.RetornarVigencia compara com '{0:yyyy-MM-dd}' — a data sem hora.
        var data = dataBase.Date;
        var vigencia = (await readContext.Database.SqlQuery<int>($"""
            SELECT TOP 1 IDGLOREGRACARTAOVIGENCIA AS Value FROM GLOREGRACARTAOVIGENCIA
            WHERE IDGLOREGRACARTAO = {idRegraCartao} AND (VIGENCIAINICIO <= {data} AND (VIGENCIAFIM >= {data} OR VIGENCIAFIM IS NULL))
            ORDER BY IDGLOREGRACARTAOVIGENCIA
            """).ToListAsync(cancellationToken)).Cast<int?>().FirstOrDefault();
        if (vigencia is not int idVigencia)
            return null;

        return (await readContext.Database.SqlQuery<TaxaLinha>($"""
            SELECT IDGLOREGRACARTAOVIGENCIATAXA AS IdRegraCartaoVigenciaTaxa, NUMEROPARCELA AS NumeroParcela, IDOPERADOR AS IdOperador,
                   TAXA AS Taxa, USATAXABANDEIRA AS UsaTaxaBandeira
            FROM GLOREGRACARTAOVIGENCIATAXA WHERE IDGLOREGRACARTAOVIGENCIA = {idVigencia}
            ORDER BY IDGLOREGRACARTAOVIGENCIATAXA
            """).ToListAsync(cancellationToken))
            .Select(t => new RegraCartaoTaxaInfo(t.IdRegraCartaoVigenciaTaxa, t.NumeroParcela, t.IdOperador, t.Taxa, t.UsaTaxaBandeira != 0))
            .ToList();
    }

    public async Task<decimal?> ObterTaxaBandeiraAsync(int idRegraCartaoVigenciaTaxa, int idBandeiraCartao, CancellationToken cancellationToken = default)
        => (await readContext.Database.SqlQuery<decimal>($"""
            SELECT TAXA AS Value FROM GLOREGRACARTAOVIGENCIATAXABANDEIRA
            WHERE IDGLOREGRACARTAOVIGENCIATAXA = {idRegraCartaoVigenciaTaxa} AND IDGLOBANDEIRACARTAO = {idBandeiraCartao}
            ORDER BY IDGLOREGRACARTAOVIGENCIATAXABANDEIRA
            """).ToListAsync(cancellationToken)).Cast<decimal?>().FirstOrDefault();

    public async Task<CondicaoMovimentoCartaoInfo?> ObterCondicaoPagamentoAsync(int idCondicaoPagamento, CancellationToken cancellationToken = default)
    {
        var l = (await readContext.Database.SqlQuery<CondicaoLinha>($"""
            SELECT IDGLOCONDICAOPAGAMENTO AS IdCondicaoPagamento, DESCRICAO AS Descricao, IDTIPOCONDICAOPAGTO AS IdTipo,
                   IDDISPONIBILIDADE AS IdDisponibilidade, ALTERAPARCELAS AS AlteraParcelas
            FROM GLOCONDICAOPAGAMENTO WHERE IDGLOCONDICAOPAGAMENTO = {idCondicaoPagamento}
            """).ToListAsync(cancellationToken)).FirstOrDefault();
        return l is null
            ? null
            : new CondicaoMovimentoCartaoInfo(l.IdCondicaoPagamento, l.Descricao ?? string.Empty,
                l.IdTipo is int t ? (CondicaoPagtoTipo)t : null,
                l.IdDisponibilidade is int d ? (Disponibilidade)d : null,
                (l.AlteraParcelas ?? 0) != 0);
    }

    private static FormaPagamentoInfo? Converter(FormaLinha? l)
        => l is null
            ? null
            : new FormaPagamentoInfo(l.IdFormaPagamento, l.Descricao ?? string.Empty, (FormaPagtoTipo)l.IdTipo, (l.Ativo ?? 0) != 0,
                (l.UsaIntegracao ?? 0) != 0, (l.ReceberDadosFilial ?? 0) != 0,
                l.IdIndicador is int ind ? (IndicadorParcelaCartaoCredito)ind : null);
}
