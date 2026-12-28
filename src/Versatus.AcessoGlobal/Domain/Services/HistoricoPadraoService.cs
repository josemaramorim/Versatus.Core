using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Versatus.AcessoGlobal.Domain.DTOs;
using Versatus.AcessoGlobal.Domain.Entities;
using Versatus.AcessoGlobal.Domain.Repositories;
using Versatus.AcessoGlobal.Infrastructure;
using Versatus.Framework.Context;
using Versatus.Framework.Pagination;
using Versatus.Framework.Sequences;
using Versatus.Framework.Validation;

namespace Versatus.AcessoGlobal.Domain.Services;

// Origem: acesso.global/HistoricoPadrao.cs (Validate:67-72, OnBeforeExecutarPersistir:77-93, ValidarTextoPadrao:98-112)
// + cliente/aplicativo.acesso.global/FHistoricoPadrao.cs (FBaseCadastro: lista, novo, alterar, excluir).
// Spec: docs/spec_fhistoricopadrao.md v1.0 — VAL-HP-01..04, OP-HP-01..03, HP-B1, HP-D1, HP-D2 (E5-T09b0a).
public class HistoricoPadraoService : IHistoricoPadraoService
{
    /// <summary>GLOTIPOENUMERADO pai dos processos ([TipoEnumerado(129)] do ProcessoOrigem).</summary>
    public const int IdTipoEnumeradoProcesso = 129;

    /// <summary>ControleErro.cs:290-291 (ObjetoNegocioMensagem.HistoricoRegraInvalida).</summary>
    public const string MsgRegraInvalida = "A propriedade {0} não é válida para a regra do Histórico Padrão.";

    /// <summary>ControleErro.cs:283-284 (PropriedadeObrigatoria), com o rótulo do campo.</summary>
    public const string MsgDescricaoObrigatoria = "O campo Descrição é obrigatório";

    public const string MsgDescricaoTamanho = "A descrição deve ter no máximo 100 caracteres.";

    /// <summary>VAL-HP-04 (Regra 19) — nova: no legado o combo impedia um processo fora do enumerado.</summary>
    public const string MsgProcessoInvalido = "Processo inválido.";

    /// <summary>HP-D1 — nova: no legado a FK recusava com erro de banco.</summary>
    public const string MsgEmUso = "Este histórico padrão está sendo usado e não pode ser excluído.";

    private const string SequencialNome = "HistoricoPadrao";

    private readonly AcessoGlobalDbContext _context;
    private readonly AcessoGlobalReadDbContext _read;
    private readonly IGeradorSequencial _geradorSequencial;
    private readonly IContextoExecucao _contexto;
    private readonly IHistoricoPadraoReferencias _referencias;

    public HistoricoPadraoService(
        AcessoGlobalDbContext context,
        AcessoGlobalReadDbContext read,
        IGeradorSequencial geradorSequencial,
        IContextoExecucao contexto,
        IHistoricoPadraoReferencias referencias)
    {
        _context = context;
        _read = read;
        _geradorSequencial = geradorSequencial;
        _contexto = contexto;
        _referencias = referencias;
    }

    public async Task<PagedResult<HistoricoPadraoResponseDto>> ListarPaginadoAsync(int page, int limit, string? search,
        bool? ativo, int? idProcesso, CancellationToken cancellationToken = default)
    {
        var query = _read.HistoricosPadrao.AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(search))
            query = query.Where(h => h.Descricao.Contains(search));
        if (ativo.HasValue)
            query = query.Where(h => h.Ativo == ativo.Value);
        if (idProcesso.HasValue)
            query = idProcesso.Value == 0
                ? query.Where(h => h.IdProcesso == null || h.IdProcesso == 0)
                : query.Where(h => h.IdProcesso == idProcesso.Value);

        // SQL Server 2008: materializa antes de paginar.
        var todos = await query.OrderBy(h => h.Descricao).ToListAsync(cancellationToken);
        var nomes = await NomesProcessosAsync(cancellationToken);

        if (page < 1) page = 1;
        if (limit < 1) limit = 10;
        var pagina = todos.Skip((page - 1) * limit).Take(limit).Select(h => ParaDto(h, nomes)).ToList();

        return new PagedResult<HistoricoPadraoResponseDto>(pagina, todos.Count);
    }

    public async Task<HistoricoPadraoResponseDto?> ObterPorIdAsync(int id, CancellationToken cancellationToken = default)
    {
        var h = await _read.HistoricosPadrao.AsNoTracking()
            .FirstOrDefaultAsync(x => x.IdHistoricoPadrao == id, cancellationToken);
        return h == null ? null : ParaDto(h, await NomesProcessosAsync(cancellationToken));
    }

    public async Task<IReadOnlyList<HistoricoPadraoLookupDto>> LookupAsync(string? texto, int? idProcesso,
        CancellationToken cancellationToken = default)
    {
        var query = _read.HistoricosPadrao.AsNoTracking().Where(h => h.Ativo);

        if (!string.IsNullOrWhiteSpace(texto))
        {
            var t = texto.Trim();
            query = int.TryParse(t, out var id)
                ? query.Where(h => h.IdHistoricoPadrao == id || h.Descricao.Contains(t))
                : query.Where(h => h.Descricao.Contains(t));
        }
        if (idProcesso.HasValue)
            query = query.Where(h => h.IdProcesso == idProcesso.Value);

        var lista = await query.OrderBy(h => h.Descricao).ToListAsync(cancellationToken);
        return lista.Select(h => new HistoricoPadraoLookupDto(h.IdHistoricoPadrao, h.Descricao, h.IdProcesso, h.TextoPadrao))
            .ToList();
    }

    /// <summary>O 0 ("Não informado") e os filhos do 129, pela ORDEM do banco (Regra 19), com os campos do catálogo.</summary>
    public async Task<IReadOnlyList<HistoricoPadraoProcessoDto>> ListarProcessosAsync(CancellationToken cancellationToken = default)
    {
        var linhas = await _read.TiposEnumerados.AsNoTracking()
            .Where(t => t.IdTipoEnumeradoPai == IdTipoEnumeradoProcesso || t.IdTipoEnumerado == 0)
            .ToListAsync(cancellationToken);

        return linhas
            .OrderBy(t => t.IdTipoEnumerado == 0 ? 0 : 1)
            .ThenBy(t => t.Ordem)
            .Select(t => new HistoricoPadraoProcessoDto(t.IdTipoEnumerado, t.Descricao, HistoricoPadraoCatalogo.CamposDo(t.IdTipoEnumerado)))
            .ToList();
    }

    public IReadOnlyList<string> ListarCampos(int? idProcesso) => HistoricoPadraoCatalogo.CamposDo(idProcesso);

    public async Task<Result<HistoricoPadraoResponseDto>> CriarAsync(SalvarHistoricoPadraoDto dto,
        CancellationToken cancellationToken = default)
    {
        var erros = await ValidarAsync(dto, cancellationToken);
        if (erros.Count > 0)
            return Result<HistoricoPadraoResponseDto>.Fail(erros.ToArray());

        var agora = DateTime.Now;
        var h = new HistoricoPadrao
        {
            IdHistoricoPadrao = await _geradorSequencial.ProximoAsync(SequencialNome, SequencialTipo.Geral, cancellationToken),
            Descricao = dto.Descricao,
            Ativo = dto.Ativo,
            IdProcesso = dto.IdProcesso,
            TextoPadrao = dto.TextoPadrao,
            // OnBeforeExecutarPersistir (!IsPersisted): usuário, data e hora do servidor
            IdUsuarioInclusao = _contexto.IdUsuario,
            DataInclusao = agora.Date,
            HoraInclusao = agora,
        };

        _context.HistoricosPadrao.Add(h);
        await _context.SaveChangesAsync(cancellationToken);

        return Result<HistoricoPadraoResponseDto>.Ok(ParaDto(h, await NomesProcessosAsync(cancellationToken)));
    }

    public async Task<Result<HistoricoPadraoResponseDto>> AtualizarAsync(int id, SalvarHistoricoPadraoDto dto,
        CancellationToken cancellationToken = default)
    {
        var h = await _context.HistoricosPadrao.FirstOrDefaultAsync(x => x.IdHistoricoPadrao == id, cancellationToken);
        if (h == null)
            return Result<HistoricoPadraoResponseDto>.Fail(
                new ValidationError("IdHistoricoPadrao", $"Histórico padrão com ID {id} não encontrado."));

        var erros = await ValidarAsync(dto, cancellationToken);
        if (erros.Count > 0)
            return Result<HistoricoPadraoResponseDto>.Fail(erros.ToArray());

        var agora = DateTime.Now;
        h.Descricao = dto.Descricao;
        h.Ativo = dto.Ativo;
        h.IdProcesso = dto.IdProcesso;
        h.TextoPadrao = dto.TextoPadrao;
        // OnBeforeExecutarPersistir (IsPersisted): só a auditoria de alteração
        h.IdUsuarioAlteracao = _contexto.IdUsuario;
        h.DataAlteracao = agora.Date;
        h.HoraAlteracao = agora;

        await _context.SaveChangesAsync(cancellationToken);
        return Result<HistoricoPadraoResponseDto>.Ok(ParaDto(h, await NomesProcessosAsync(cancellationToken)));
    }

    public async Task<Result<bool>> ExcluirAsync(int id, CancellationToken cancellationToken = default)
    {
        var h = await _context.HistoricosPadrao.FirstOrDefaultAsync(x => x.IdHistoricoPadrao == id, cancellationToken);
        if (h == null)
            return Result<bool>.Fail(new ValidationError("IdHistoricoPadrao", $"Histórico padrão com ID {id} não encontrado."));

        // HP-D1: confere as FKs antes, em vez de deixar o banco recusar
        if (await _referencias.EmUsoAsync(id, cancellationToken))
            return Result<bool>.Fail(new ValidationError("IdHistoricoPadrao", MsgEmUso));

        _context.HistoricosPadrao.Remove(h);
        await _context.SaveChangesAsync(cancellationToken);
        return Result<bool>.Ok(true);
    }

    private async Task<List<ValidationError>> ValidarAsync(SalvarHistoricoPadraoDto dto, CancellationToken cancellationToken)
    {
        var erros = new List<ValidationError>();

        // VAL-HP-02 / VAL-HP-03
        if (string.IsNullOrWhiteSpace(dto.Descricao))
            erros.Add(new ValidationError("Descricao", MsgDescricaoObrigatoria));
        else if (dto.Descricao.Length > 100)
            erros.Add(new ValidationError("Descricao", MsgDescricaoTamanho));

        // VAL-HP-04 (Regra 19): o código tem de existir no GLOTIPOENUMERADO (filho do 129, ou o 0)
        if (dto.IdProcesso is { } idProcesso && idProcesso != 0)
        {
            var existe = await _read.TiposEnumerados.AsNoTracking()
                .AnyAsync(t => t.IdTipoEnumerado == idProcesso && t.IdTipoEnumeradoPai == IdTipoEnumeradoProcesso, cancellationToken);
            if (!existe)
            {
                erros.Add(new ValidationError("IdProcesso", MsgProcessoInvalido));
                return erros;
            }
        }

        // VAL-HP-01: a primeira marcação inválida interrompe (o legado lança na primeira)
        var invalida = HistoricoPadraoCatalogo.PrimeiraMarcacaoInvalida(dto.IdProcesso, dto.TextoPadrao);
        if (invalida != null)
            erros.Add(new ValidationError("TextoPadrao", string.Format(MsgRegraInvalida, invalida)));

        return erros;
    }

    private async Task<Dictionary<int, string>> NomesProcessosAsync(CancellationToken cancellationToken)
    {
        var linhas = await _read.TiposEnumerados.AsNoTracking()
            .Where(t => t.IdTipoEnumeradoPai == IdTipoEnumeradoProcesso || t.IdTipoEnumerado == 0)
            .Select(t => new { t.IdTipoEnumerado, t.Descricao })
            .ToListAsync(cancellationToken);
        return linhas.GroupBy(t => t.IdTipoEnumerado).ToDictionary(g => g.Key, g => g.First().Descricao);
    }

    private static HistoricoPadraoResponseDto ParaDto(HistoricoPadrao h, IReadOnlyDictionary<int, string> nomes) =>
        new(h.IdHistoricoPadrao, h.Descricao, h.Ativo, h.IdProcesso,
            nomes.TryGetValue(h.IdProcesso ?? 0, out var nome) ? nome : null,
            h.TextoPadrao, h.IdUsuarioInclusao, h.DataInclusao, h.HoraInclusao,
            h.IdUsuarioAlteracao, h.DataAlteracao, h.HoraAlteracao);
}
