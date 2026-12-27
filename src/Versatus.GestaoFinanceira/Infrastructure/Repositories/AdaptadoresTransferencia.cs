using Microsoft.EntityFrameworkCore;
using Versatus.Framework.Context;
using Versatus.GestaoFinanceira.Application.Ports;
using Versatus.SharedKernel.Enums;

namespace Versatus.GestaoFinanceira.Infrastructure.Repositories;

// Adapter SQL só leitura da porta dos valores padrão da transferência (E5-T04d2): VWLCAIXABANCOUSUARIO e
// GLOOPERACAO / GLOOPERACAOBANCO / GLOOPERACAOCAIXA, lidas por referência do MOD-02.
public class TransferenciaCadastroConsulta(GestaoFinanceiraReadDbContext readContext, IContextoExecucao contexto) : ITransferenciaCadastroConsulta
{
    private sealed record ContaLinha(int IdCaixaBanco, int IdTipoConta, int? IdTipoContaCaixa, int? IdTipoContaBancaria,
        int PossuiContaVinculada, int? IdContaBancariaVinculada);

    private sealed record OperacaoLinha(int IdOperacao, int IdTipoOperacao, int? IdOperacaoContaInvestimento, int? IdOperacaoBancoMovimento,
        int? IdOperacaoCaixaMovtoFinanceiro, int? IdOperacaoBancoMovtoCaixa);

    public async Task<CaixaBancoTransferenciaInfo?> ObterContaAsync(int idCaixaBanco, CancellationToken cancellationToken = default)
    {
        var filial = contexto.IdFilial;
        var l = (await readContext.Database.SqlQuery<ContaLinha>($"""
            SELECT TOP 1 IDFINCAIXABANCO AS IdCaixaBanco, IDTIPOCONTA AS IdTipoConta, IDTIPOCONTACAIXA AS IdTipoContaCaixa,
                   IDTIPOCONTABANCARIA AS IdTipoContaBancaria, POSSUICONTAVINCULADA AS PossuiContaVinculada,
                   IDFINCONTABANCARIAVINCULADA AS IdContaBancariaVinculada
            FROM VWLCAIXABANCOUSUARIO
            WHERE IDGLOFILIAL = {filial} AND IDFINCAIXABANCO = {idCaixaBanco}
            """).ToListAsync(cancellationToken)).FirstOrDefault();

        return l is null
            ? null
            : new CaixaBancoTransferenciaInfo(l.IdCaixaBanco, (ContaTipo)l.IdTipoConta, (TipoContaCaixa?)l.IdTipoContaCaixa,
                (TipoContaBancaria?)l.IdTipoContaBancaria, l.PossuiContaVinculada != 0, l.IdContaBancariaVinculada);
    }

    // O legado devolve o 1º item da consulta, sem ordem explícita; aqui a ordem é pelo id da conta, para ser estável.
    public async Task<int?> ObterPrimeiraContaAsync(FiltroContaTransferencia filtro, CancellationToken cancellationToken = default)
    {
        var filial = contexto.IdFilial;
        var tipoConta = (int)filtro.TipoConta;
        var id = filtro.IdCaixaBanco;
        var tipoCaixa = (int?)filtro.ContaCaixaTipo;
        var tipoBanco = (int?)filtro.ContaBancariaTipo;
        var usaVinculado = filtro.UsaCaixaVinculado ? 1 : 0;
        var usuario = $"%|{contexto.IdUsuario}|%";
        int? possui = filtro.PossuiContaVinculada is bool p ? (p ? 1 : 0) : null;
        var vinculada = filtro.IdContaBancariaVinculada;

        var l = await readContext.Database.SqlQuery<int>($"""
            SELECT TOP 1 IDFINCAIXABANCO AS Value
            FROM VWLCAIXABANCOUSUARIO
            WHERE IDGLOFILIAL = {filial} AND ATIVO = 1 AND IDTIPOCONTA = {tipoConta}
              AND ({id} IS NULL OR IDFINCAIXABANCO = {id})
              AND ({tipoCaixa} IS NULL OR IDTIPOCONTACAIXA = {tipoCaixa})
              AND ({tipoBanco} IS NULL OR IDTIPOCONTABANCARIA = {tipoBanco})
              AND ({usaVinculado} = 0 OR USUARIO LIKE {usuario} OR USUARIO IS NULL)
              AND ({possui} IS NULL OR POSSUICONTAVINCULADA = {possui})
              AND ({vinculada} IS NULL OR IDFINCONTABANCARIAVINCULADA = {vinculada})
            ORDER BY IDFINCAIXABANCO
            """).ToListAsync(cancellationToken);

        return l.Count == 0 ? null : l[0];
    }

    public async Task<OperacaoTransferenciaInfo?> ObterOperacaoAsync(int idOperacao, CancellationToken cancellationToken = default)
    {
        var l = (await readContext.Database.SqlQuery<OperacaoLinha>($"""
            SELECT O.IDGLOOPERACAO AS IdOperacao, O.IDGLOTIPOOPERACAO AS IdTipoOperacao,
                   B.IDOPERACAOCONTAINVESTIMENTO AS IdOperacaoContaInvestimento, B.IDOPERACAOBANCOMOVIMENTO AS IdOperacaoBancoMovimento,
                   B.IDOPERACAOCAIXAMOVTOFINANCEIRO AS IdOperacaoCaixaMovtoFinanceiro, C.IDOPERACAOBANCOMOVTOCAIXA AS IdOperacaoBancoMovtoCaixa
            FROM GLOOPERACAO O
            LEFT JOIN GLOOPERACAOBANCO B ON B.IDGLOOPERACAO = O.IDGLOOPERACAO
            LEFT JOIN GLOOPERACAOCAIXA C ON C.IDGLOOPERACAO = O.IDGLOOPERACAO
            WHERE O.IDGLOOPERACAO = {idOperacao}
            """).ToListAsync(cancellationToken)).FirstOrDefault();

        return l is null
            ? null
            : new OperacaoTransferenciaInfo(l.IdOperacao, l.IdTipoOperacao, l.IdOperacaoContaInvestimento, l.IdOperacaoBancoMovimento,
                l.IdOperacaoCaixaMovtoFinanceiro, l.IdOperacaoBancoMovtoCaixa);
    }
}
