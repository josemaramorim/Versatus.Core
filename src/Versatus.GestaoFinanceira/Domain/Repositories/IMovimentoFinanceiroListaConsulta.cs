using Versatus.GestaoFinanceira.Domain.DTOs;

namespace Versatus.GestaoFinanceira.Domain.Repositories;

/// <summary>
/// Listagem do lançamento manual (E5-T07a) sobre a view VWLMOVIMENTOFINANCEIRO — a MovimentoFinanceiroConsulta do legado
/// (Consultas/MovimentoFinanceiroConsulta.cs), que a FMovimentoCaixaBanco usa na pesquisa. Só leitura.
/// </summary>
public interface IMovimentoFinanceiroListaConsulta
{
    /// <summary>Todos os movimentos da filial que passam no filtro (a paginação é feita em memória — Artigo VII.5).</summary>
    Task<IReadOnlyList<MovimentoListaDto>> ListarAsync(int idFilial, FiltroMovimentoDto filtro, CancellationToken cancellationToken = default);
}
