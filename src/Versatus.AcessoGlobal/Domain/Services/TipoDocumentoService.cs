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

// Origem: acesso.global/TipoDocumento.cs (OnBeforeExecutarPersistir:71-87, ExecutarPersistir/UpdateSequencial:92-130,
// ExecutarExcluir/RemoverSequencial:101-160, RetornarSequencialIniciado:165-179, NomeSequencial:186-189)
// + cliente/aplicativo.acesso.global/FTipoDocumento.cs (FBaseCadastro; binderControl_AfterAction:256-263).
// Spec: docs/spec_ftipodocumento.md v1.0 — VAL-TD-01..06, OP-TD-01..04, TD-B1, TD-D1, TD-D2 (E5-T09b0b).
public class TipoDocumentoService : ITipoDocumentoService
{
    /// <summary>GLOTIPOENUMERADO pai das disponibilidades ([TipoEnumerado(465)] do DisponibilidadeTipoDocumento).</summary>
    public const int IdTipoEnumeradoDisponibilidade = 465;

    public const string Tabela = "GLOTIPODOCUMENTO";

    /// <summary>ControleErro.cs:283-284 (PropriedadeObrigatoria), com o rótulo do campo.</summary>
    public const string MsgDescricaoObrigatoria = "O campo Descrição é obrigatório";
    public const string MsgDescricaoTamanho = "A descrição deve ter no máximo 100 caracteres.";
    public const string MsgSiglaObrigatoria = "O campo Sigla é obrigatório";
    public const string MsgSiglaTamanho = "A sigla deve ter no máximo 5 caracteres.";

    /// <summary>VAL-TD-05 (Regra 19) — nova: no legado o combo impedia uma disponibilidade fora do enumerado.</summary>
    public const string MsgDisponibilidadeInvalida = "Disponibilidade inválida.";

    /// <summary>TD-D2 / VAL-TD-06 — nova: no legado só a tela travava o campo (UI-T01).</summary>
    public const string MsgSequencialIniciado = "O sequencial deste tipo de documento já foi iniciado e não pode ser desligado.";

    /// <summary>TD-D1 — nova: no legado a FK recusava com erro de banco.</summary>
    public const string MsgEmUso = "Este tipo de documento está sendo usado e não pode ser excluído.";

    private const string SequencialNome = "TipoDocumento";

    private readonly AcessoGlobalDbContext _context;
    private readonly AcessoGlobalReadDbContext _read;
    private readonly IGeradorSequencial _geradorSequencial;
    private readonly ISequencialManutencao _sequencialManutencao;
    private readonly IContextoExecucao _contexto;
    private readonly ITabelaReferencias _referencias;

    public TipoDocumentoService(
        AcessoGlobalDbContext context,
        AcessoGlobalReadDbContext read,
        IGeradorSequencial geradorSequencial,
        ISequencialManutencao sequencialManutencao,
        IContextoExecucao contexto,
        ITabelaReferencias referencias)
    {
        _context = context;
        _read = read;
        _geradorSequencial = geradorSequencial;
        _sequencialManutencao = sequencialManutencao;
        _contexto = contexto;
        _referencias = referencias;
    }

    /// <summary>TipoDocumento.NomeSequencial (186-189): o mesmo nome que o documento financeiro usa na numeração.</summary>
    public static string NomeSequencial(int idTipoDocumento) => "Documento" + idTipoDocumento;

    public async Task<PagedResult<TipoDocumentoResponseDto>> ListarPaginadoAsync(int page, int limit, string? search,
        bool? ativo, int? idDisponibilidade, CancellationToken cancellationToken = default)
    {
        var query = _read.TiposDocumento.AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(search))
            query = query.Where(t => t.Descricao.Contains(search) || t.SiglaDocumento.Contains(search));
        if (ativo.HasValue)
            query = query.Where(t => t.Ativo == ativo.Value);
        if (idDisponibilidade.HasValue)
            query = query.Where(t => t.IdDisponibilidade == idDisponibilidade.Value);

        // SQL Server 2008: materializa antes de paginar.
        var todos = await query.OrderBy(t => t.Descricao).ToListAsync(cancellationToken);
        var nomes = await NomesDisponibilidadesAsync(cancellationToken);

        if (page < 1) page = 1;
        if (limit < 1) limit = 10;
        // A lista não mostra a trava do sequencial (só o detalhe a usa): sem consulta por linha.
        var pagina = todos.Skip((page - 1) * limit).Take(limit).Select(t => ParaDto(t, false, nomes)).ToList();

        return new PagedResult<TipoDocumentoResponseDto>(pagina, todos.Count);
    }

    public async Task<TipoDocumentoResponseDto?> ObterPorIdAsync(int id, CancellationToken cancellationToken = default)
    {
        var t = await _read.TiposDocumento.AsNoTracking().FirstOrDefaultAsync(x => x.IdTipoDocumento == id, cancellationToken);
        return t == null ? null : await ParaDtoAsync(t, cancellationToken);
    }

    public async Task<IReadOnlyList<TipoDocumentoLookupDto>> LookupAsync(string? texto, IReadOnlyCollection<int>? idsDisponibilidade,
        CancellationToken cancellationToken = default)
    {
        var query = _read.TiposDocumento.AsNoTracking().Where(t => t.Ativo);

        if (!string.IsNullOrWhiteSpace(texto))
        {
            var termo = texto.Trim();
            query = int.TryParse(termo, out var id)
                ? query.Where(t => t.IdTipoDocumento == id || t.Descricao.Contains(termo) || t.SiglaDocumento.Contains(termo))
                : query.Where(t => t.Descricao.Contains(termo) || t.SiglaDocumento.Contains(termo));
        }
        if (idsDisponibilidade is { Count: > 0 })
            query = query.Where(t => idsDisponibilidade.Contains(t.IdDisponibilidade));

        var lista = await query.OrderBy(t => t.Descricao).ToListAsync(cancellationToken);
        return lista.Select(t => new TipoDocumentoLookupDto(t.IdTipoDocumento, t.Descricao, t.SiglaDocumento, t.IdDisponibilidade))
            .ToList();
    }

    /// <summary>Os filhos do 465 pela ORDEM do banco (Regra 19).</summary>
    public async Task<IReadOnlyList<TipoDocumentoDisponibilidadeDto>> ListarDisponibilidadesAsync(
        CancellationToken cancellationToken = default)
    {
        var linhas = await _read.TiposEnumerados.AsNoTracking()
            .Where(t => t.IdTipoEnumeradoPai == IdTipoEnumeradoDisponibilidade)
            .ToListAsync(cancellationToken);

        return linhas.OrderBy(t => t.Ordem)
            .Select(t => new TipoDocumentoDisponibilidadeDto(t.IdTipoEnumerado, t.Descricao))
            .ToList();
    }

    public async Task<Result<TipoDocumentoResponseDto>> CriarAsync(SalvarTipoDocumentoDto dto,
        CancellationToken cancellationToken = default)
    {
        var erros = await ValidarAsync(dto, cancellationToken);
        if (erros.Count > 0)
            return Result<TipoDocumentoResponseDto>.Fail(erros.ToArray());

        // OP-TD-01: o tipo e o sequencial dele numa transação só
        await using var transacao = await AbrirTransacaoAsync(cancellationToken);

        var agora = DateTime.Now;
        var t = new TipoDocumento
        {
            IdTipoDocumento = await _geradorSequencial.ProximoAsync(SequencialNome, SequencialTipo.Geral, cancellationToken),
            Descricao = dto.Descricao,
            SiglaDocumento = dto.SiglaDocumento,
            Ativo = dto.Ativo,
            Sequencial = dto.Sequencial,
            IdDisponibilidade = dto.IdDisponibilidade,
            // OnBeforeExecutarPersistir (!IsPersisted): usuário, data e hora do servidor
            IdUsuarioInclusao = _contexto.IdUsuario,
            DataInclusao = agora.Date,
            HoraInclusao = agora,
        };

        _context.TiposDocumento.Add(t);
        await _context.SaveChangesAsync(cancellationToken);
        await AtualizarSequencialAsync(t, cancellationToken);
        if (transacao != null) await transacao.CommitAsync(cancellationToken);

        return Result<TipoDocumentoResponseDto>.Ok(await ParaDtoAsync(t, cancellationToken));
    }

    public async Task<Result<TipoDocumentoResponseDto>> AtualizarAsync(int id, SalvarTipoDocumentoDto dto,
        CancellationToken cancellationToken = default)
    {
        var t = await _context.TiposDocumento.FirstOrDefaultAsync(x => x.IdTipoDocumento == id, cancellationToken);
        if (t == null)
            return Result<TipoDocumentoResponseDto>.Fail(
                new ValidationError("IdTipoDocumento", $"Tipo de documento com ID {id} não encontrado."));

        var erros = await ValidarAsync(dto, cancellationToken);
        // VAL-TD-06 (TD-D2): o legado só travava o campo na tela
        if (erros.Count == 0 && t.Sequencial && !dto.Sequencial
            && await _sequencialManutencao.IniciadoAsync(NomeSequencial(id), cancellationToken))
            erros.Add(new ValidationError("Sequencial", MsgSequencialIniciado));
        if (erros.Count > 0)
            return Result<TipoDocumentoResponseDto>.Fail(erros.ToArray());

        await using var transacao = await AbrirTransacaoAsync(cancellationToken);

        var agora = DateTime.Now;
        t.Descricao = dto.Descricao;
        t.SiglaDocumento = dto.SiglaDocumento;
        t.Ativo = dto.Ativo;
        t.Sequencial = dto.Sequencial;
        t.IdDisponibilidade = dto.IdDisponibilidade;
        // OnBeforeExecutarPersistir (IsPersisted): só a auditoria de alteração
        t.IdUsuarioAlteracao = _contexto.IdUsuario;
        t.DataAlteracao = agora.Date;
        t.HoraAlteracao = agora;

        await _context.SaveChangesAsync(cancellationToken);
        await AtualizarSequencialAsync(t, cancellationToken);
        if (transacao != null) await transacao.CommitAsync(cancellationToken);

        return Result<TipoDocumentoResponseDto>.Ok(await ParaDtoAsync(t, cancellationToken));
    }

    public async Task<Result<bool>> ExcluirAsync(int id, CancellationToken cancellationToken = default)
    {
        var t = await _context.TiposDocumento.FirstOrDefaultAsync(x => x.IdTipoDocumento == id, cancellationToken);
        if (t == null)
            return Result<bool>.Fail(new ValidationError("IdTipoDocumento", $"Tipo de documento com ID {id} não encontrado."));

        // TD-D1: confere as FKs antes, em vez de deixar o banco recusar
        if (await _referencias.EmUsoAsync(Tabela, id, cancellationToken))
            return Result<bool>.Fail(new ValidationError("IdTipoDocumento", MsgEmUso));

        // OP-TD-03 (ExecutarExcluir): RemoverSequencial antes do base.ExecutarExcluir, na mesma transação
        await using var transacao = await AbrirTransacaoAsync(cancellationToken);
        await _sequencialManutencao.RemoverAsync(NomeSequencial(id), cancellationToken);
        _context.TiposDocumento.Remove(t);
        await _context.SaveChangesAsync(cancellationToken);
        if (transacao != null) await transacao.CommitAsync(cancellationToken);
        return Result<bool>.Ok(true);
    }

    // Uma transação própria, ou a do chamador se já houver uma aberta no contexto (o sequencial grava nela).
    private async Task<Microsoft.EntityFrameworkCore.Storage.IDbContextTransaction?> AbrirTransacaoAsync(CancellationToken cancellationToken) =>
        _context.Database.CurrentTransaction != null ? null : await _context.Database.BeginTransactionAsync(cancellationToken);

    // UpdateSequencial (110-130): ligado → cria a linha se não existir (tipo Filial); desligado → remove se existir
    private Task AtualizarSequencialAsync(TipoDocumento t, CancellationToken cancellationToken) =>
        t.Sequencial
            ? _sequencialManutencao.GarantirAsync(NomeSequencial(t.IdTipoDocumento), SequencialTipo.Filial, cancellationToken)
            : _sequencialManutencao.RemoverAsync(NomeSequencial(t.IdTipoDocumento), cancellationToken);

    private async Task<List<ValidationError>> ValidarAsync(SalvarTipoDocumentoDto dto, CancellationToken cancellationToken)
    {
        var erros = new List<ValidationError>();

        // VAL-TD-01 / 02
        if (string.IsNullOrWhiteSpace(dto.Descricao))
            erros.Add(new ValidationError("Descricao", MsgDescricaoObrigatoria));
        else if (dto.Descricao.Length > 100)
            erros.Add(new ValidationError("Descricao", MsgDescricaoTamanho));

        // VAL-TD-03 / 04
        if (string.IsNullOrWhiteSpace(dto.SiglaDocumento))
            erros.Add(new ValidationError("SiglaDocumento", MsgSiglaObrigatoria));
        else if (dto.SiglaDocumento.Length > 5)
            erros.Add(new ValidationError("SiglaDocumento", MsgSiglaTamanho));

        // VAL-TD-05 (Regra 19): o código tem de existir no GLOTIPOENUMERADO, filho do 465
        var existe = await _read.TiposEnumerados.AsNoTracking()
            .AnyAsync(t => t.IdTipoEnumerado == dto.IdDisponibilidade && t.IdTipoEnumeradoPai == IdTipoEnumeradoDisponibilidade,
                cancellationToken);
        if (!existe)
            erros.Add(new ValidationError("IdDisponibilidade", MsgDisponibilidadeInvalida));

        return erros;
    }

    private async Task<Dictionary<int, string>> NomesDisponibilidadesAsync(CancellationToken cancellationToken)
    {
        var linhas = await _read.TiposEnumerados.AsNoTracking()
            .Where(t => t.IdTipoEnumeradoPai == IdTipoEnumeradoDisponibilidade)
            .Select(t => new { t.IdTipoEnumerado, t.Descricao })
            .ToListAsync(cancellationToken);
        return linhas.GroupBy(t => t.IdTipoEnumerado).ToDictionary(g => g.Key, g => g.First().Descricao);
    }

    // OP-TD-04: SequencialIniciado = "Gerar sequencial" ligado e o primeiro item com NUMERO > 0
    private async Task<TipoDocumentoResponseDto> ParaDtoAsync(TipoDocumento t, CancellationToken cancellationToken)
    {
        var iniciado = t.Sequencial && await _sequencialManutencao.IniciadoAsync(NomeSequencial(t.IdTipoDocumento), cancellationToken);
        return ParaDto(t, iniciado, await NomesDisponibilidadesAsync(cancellationToken));
    }

    private static TipoDocumentoResponseDto ParaDto(TipoDocumento t, bool sequencialIniciado, IReadOnlyDictionary<int, string> nomes) =>
        new(t.IdTipoDocumento, t.Descricao, t.SiglaDocumento, t.Ativo, t.Sequencial, sequencialIniciado, t.IdDisponibilidade,
            nomes.TryGetValue(t.IdDisponibilidade, out var nome) ? nome : null,
            t.IdUsuarioInclusao, t.DataInclusao, t.HoraInclusao, t.IdUsuarioAlteracao, t.DataAlteracao, t.HoraAlteracao);
}
