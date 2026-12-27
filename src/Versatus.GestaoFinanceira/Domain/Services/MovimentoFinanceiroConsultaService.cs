using Versatus.Framework.Context;
using Versatus.Framework.Pagination;
using Versatus.GestaoFinanceira.Domain.DTOs;
using Versatus.GestaoFinanceira.Domain.Movimentos;
using Versatus.GestaoFinanceira.Domain.Repositories;

namespace Versatus.GestaoFinanceira.Domain.Services;

// Origem: FMovimentoCaixaBanco.cs (pesquisa por IMovimentoFinanceiroConsulta, 1486-1489) + MovimentoFinanceiroConsulta.cs.
public class MovimentoFinanceiroConsultaService(IMovimentoFinanceiroListaConsulta lista, IMovimentoFinanceiroRepository repository,
    IContextoExecucao contexto) : IMovimentoFinanceiroConsultaService
{
    public async Task<PagedResult<MovimentoListaDto>> ListarPaginadoAsync(FiltroMovimentoDto filtro, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(filtro);

        // Artigo VII.5 — materializa antes de paginar (SQL Server 2008).
        var todos = await lista.ListarAsync(contexto.IdFilial, filtro, cancellationToken);
        var pagina = Math.Max(filtro.Page, 1);
        var tamanho = Math.Max(filtro.Limit, 1);
        return new PagedResult<MovimentoListaDto>([.. todos.Skip((pagina - 1) * tamanho).Take(tamanho)], todos.Count);
    }

    public async Task<MovimentoDto?> ObterPorIdAsync(int idMovimentoFinanceiro, CancellationToken cancellationToken = default)
    {
        var movimento = await repository.ObterAsync(idMovimentoFinanceiro, contexto.IdFilial, cancellationToken);
        return movimento is null ? null : MovimentoDtoMapper.ParaDto(movimento);
    }
}

/// <summary>Entidade ↔ DTOs do movimento.</summary>
public static class MovimentoDtoMapper
{
    public static MovimentoDto ParaDto(MovimentoFinanceiro m)
    {
        ArgumentNullException.ThrowIfNull(m);
        return new(m.IdMovimentoFinanceiro, m.IdFilial, m.IdCaixaBanco, m.IdOperacao, m.DataMovimento, m.Historico, m.IdNatureza,
            m.Valor, m.Documento, m.IdSituacao, m.Conciliado, m.DataConciliacao, m.DataEfetivacaoConciliacao, m.HoraEfetivacaoConciliacao,
            m.IdUsuarioEfetivacaoConciliacao, m.DataDesconciliacao, m.HoraDesconciliacao, m.IdUsuarioDesconciliacao, m.ExtratoAutomatico,
            m.IdProcessoOrigem, m.IdOrigem, m.IdOrigemTransacao, m.IdProcessoOrigemTransacao, m.IdDominioPeriodo, m.IdEntidade,
            m.LancaMovtoEntidade, m.IdNaturezaEntidade, m.TipoEntidade, m.IdUsuarioInclusao, m.DataInclusao, m.HoraInclusao);
    }

    public static MovimentoEdicaoDto ParaEdicaoDto(MovimentoFinanceiro m)
    {
        ArgumentNullException.ThrowIfNull(m);
        return new(m.IdMovimentoFinanceiro, m.IdCaixaBanco, m.IdOperacao, m.DataMovimento, m.Historico, m.IdNatureza, m.Valor,
            m.Documento, m.Conciliado, m.DataConciliacao, m.IdEntidade, m.LancaMovtoEntidade, m.IdNaturezaEntidade, m.TipoEntidade,
            m.IdProcessoOrigem);
    }

    /// <summary>O movimento em edição, na filial do usuário logado.</summary>
    public static MovimentoFinanceiro ParaEntidade(MovimentoEdicaoDto dto, int idFilial)
    {
        ArgumentNullException.ThrowIfNull(dto);
        return new MovimentoFinanceiro
        {
            IdMovimentoFinanceiro = dto.IdMovimentoFinanceiro,
            IdFilial = idFilial,
            IdCaixaBanco = dto.IdCaixaBanco,
            IdOperacao = dto.IdOperacao,
            DataMovimento = dto.DataMovimento,
            Historico = dto.Historico,
            IdNatureza = dto.IdNatureza,
            Valor = dto.Valor,
            Documento = dto.Documento,
            Conciliado = dto.Conciliado,
            DataConciliacao = dto.DataConciliacao,
            IdEntidade = dto.IdEntidade,
            LancaMovtoEntidade = dto.LancaMovtoEntidade,
            IdNaturezaEntidade = dto.IdNaturezaEntidade,
            TipoEntidade = dto.TipoEntidade,
            IdProcessoOrigem = dto.IdProcessoOrigem,
        };
    }
}
