using Microsoft.EntityFrameworkCore;
using Versatus.GestaoFinanceira.Domain.DTOs;
using Versatus.GestaoFinanceira.Domain.Repositories;
using Versatus.SharedKernel.Enums;

namespace Versatus.GestaoFinanceira.Infrastructure.Repositories;

/// <summary>
/// SQL direto na view VWLMOVIMENTOFINANCEIRO (ReadConnection). A view junta FINMOVIMENTO com a entidade (LEFT JOIN), a
/// situação e o processo de origem (GLOTIPOENUMERADO, INNER JOIN) e o caixa/banco (INNER JOIN): um movimento sem processo
/// de origem não aparece na lista, como no legado (Q28). O legado não define ordem; aqui, data e id do movimento.
/// </summary>
public class MovimentoFinanceiroListaConsulta(GestaoFinanceiraReadDbContext readContext) : IMovimentoFinanceiroListaConsulta
{
    public async Task<IReadOnlyList<MovimentoListaDto>> ListarAsync(int idFilial, FiltroMovimentoDto filtro,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(filtro);
        var idCaixaBanco = filtro.IdCaixaBanco is > 0 ? filtro.IdCaixaBanco : null;
        var situacao = (int?)filtro.Situacao;
        var natureza = filtro.Natureza is { } n && n != 0 ? (int?)n : null;
        var texto = string.IsNullOrWhiteSpace(filtro.Texto) ? null : filtro.Texto.Trim();

        var linhas = await readContext.Database.SqlQuery<Linha>($"""
            SELECT IDFINMOVIMENTO AS IdMovimentoFinanceiro, IDGLOFILIAL AS IdFilial, IDFINCAIXABANCO AS IdCaixaBanco,
                   DESCRICAOCAIXABANCO AS DescricaoCaixaBanco, IDGLOOPERACAO AS IdOperacao, IDGLOENTIDADE AS IdEntidade,
                   NOMEENTIDADE AS NomeEntidade, DATAMOVIMENTO AS DataMovimento, DATAINCLUSAO AS DataInclusao,
                   DOCUMENTO AS Documento, CAST(HISTORICO AS VARCHAR(MAX)) AS Historico, IDNATUREZA AS IdNatureza,
                   VALOR AS Valor, IDSITUACAO AS IdSituacao, SITUACAOMOVTO AS DescricaoSituacao,
                   IDPROCESSOORIGEM AS IdProcessoOrigem, PROCESSOORIGEM AS DescricaoProcessoOrigem, IDORIGEM AS IdOrigem
            FROM VWLMOVIMENTOFINANCEIRO
            WHERE IDGLOFILIAL = {idFilial}
              AND ({idCaixaBanco} IS NULL OR IDFINCAIXABANCO = {idCaixaBanco})
              AND ({filtro.DataInicial} IS NULL OR DATAMOVIMENTO >= {filtro.DataInicial})
              AND ({filtro.DataFinal} IS NULL OR DATAMOVIMENTO <= {filtro.DataFinal})
              AND ({situacao} IS NULL OR IDSITUACAO = {situacao})
              AND ({natureza} IS NULL OR IDNATUREZA = {natureza})
              AND ({texto} IS NULL OR DOCUMENTO LIKE '%' + {texto} + '%' OR HISTORICO LIKE '%' + {texto} + '%')
            ORDER BY DATAMOVIMENTO, IDFINMOVIMENTO
            """).ToListAsync(cancellationToken);

        return [.. linhas.Select(l => new MovimentoListaDto(l.IdMovimentoFinanceiro, l.IdFilial, l.IdCaixaBanco, l.DescricaoCaixaBanco,
            l.IdOperacao, l.IdEntidade, l.NomeEntidade, l.DataMovimento, l.DataInclusao, l.Documento, l.Historico,
            (NaturezaTipo)l.IdNatureza, l.Valor, (SituacaoMovimento)l.IdSituacao,
            l.DescricaoSituacao, (ProcessoOrigem?)l.IdProcessoOrigem, l.DescricaoProcessoOrigem, l.IdOrigem))];
    }

    private sealed record Linha(int IdMovimentoFinanceiro, int IdFilial, int IdCaixaBanco, string DescricaoCaixaBanco, int IdOperacao,
        int? IdEntidade, string? NomeEntidade, DateTime DataMovimento, DateTime? DataInclusao, string? Documento, string? Historico,
        int IdNatureza, decimal Valor, int IdSituacao, string DescricaoSituacao, int? IdProcessoOrigem, string DescricaoProcessoOrigem,
        int? IdOrigem);
}
