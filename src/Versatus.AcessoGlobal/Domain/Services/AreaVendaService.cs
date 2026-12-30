using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Versatus.AcessoGlobal.Domain.Commercial;
using Versatus.AcessoGlobal.Domain.DTOs;
using Versatus.AcessoGlobal.Infrastructure;
using Versatus.Framework.Context;
using Versatus.Framework.Pagination;
using Versatus.Framework.Sequences;
using Versatus.Framework.Validation;

namespace Versatus.AcessoGlobal.Domain.Services;

public interface IAreaVendaService
{
    Task<PagedResult<AreaVendaResponseDto>> ListarPaginadoAsync(int page, int limit, string? search, bool? ativo, CancellationToken ct = default);
    Task<AreaVendaResponseDto?> ObterPorIdAsync(int id, CancellationToken ct = default);
    Task<IReadOnlyList<CadastroLookupDto>> LookupAsync(string? texto, CancellationToken ct = default);
    Task<Result<AreaVendaResponseDto>> CriarAsync(SalvarAreaVendaDto dto, CancellationToken ct = default);
    Task<Result<AreaVendaResponseDto>> AtualizarAsync(int id, SalvarAreaVendaDto dto, CancellationToken ct = default);
    Task<Result<bool>> ExcluirAsync(int id, CancellationToken ct = default);
}

// Origem: acesso.global/AreaVenda.cs (FormGrade; OnBeforeExecutarPersistir = auditoria); Dependencia(Filial) e SequencialTipo.Filial — só a filial logada (CG-D2).
// Rotina 7 (cadastro em grade). Spec: docs/spec_cadastros_cliente_grade.md v1.0 — campo obrigatório, VAL-CD-01, OP-CD-01.
public class AreaVendaService : IAreaVendaService
{
    private const string SequencialNome = "AreaVenda";

    private readonly AcessoGlobalDbContext _context;
    private readonly AcessoGlobalReadDbContext _read;
    private readonly IGeradorSequencial _sequencial;
    private readonly IContextoExecucao _contexto;
    private readonly IViolacaoChaveEstrangeira _fk;
    private readonly IComissionadoConsulta _comissionados;
    private IReadOnlyDictionary<int, string> _nomes = new Dictionary<int, string>();

    public AreaVendaService(AcessoGlobalDbContext context, AcessoGlobalReadDbContext read, IGeradorSequencial sequencial,
        IContextoExecucao contexto, IViolacaoChaveEstrangeira fk, IComissionadoConsulta comissionados)
    {
        _context = context;
        _read = read;
        _sequencial = sequencial;
        _contexto = contexto;
        _fk = fk;
        _comissionados = comissionados;
    }

    public async Task<PagedResult<AreaVendaResponseDto>> ListarPaginadoAsync(int page, int limit, string? search, bool? ativo,
        CancellationToken ct = default)
    {
        var query = _read.AreasVenda.AsNoTracking().Where(t => t.IdFilial == _contexto.IdFilial).AsQueryable();
        if (!string.IsNullOrWhiteSpace(search))
            query = query.Where(t => t.Descricao.Contains(search));
        if (ativo.HasValue)
            query = query.Where(t => t.Ativo == ativo.Value);

        // SQL Server 2008: materializa antes de paginar.
        var todos = await query.OrderBy(t => t.Descricao).ToListAsync(ct);
        if (page < 1) page = 1;
        if (limit < 1) limit = 10;
        var pagina = todos.Skip((page - 1) * limit).Take(limit).ToList();
        _nomes = await _comissionados.NomesAsync(_contexto.IdFilial, pagina.Where(t => t.IdComissionado != null).Select(t => t.IdComissionado!.Value), ct);
        return new PagedResult<AreaVendaResponseDto>(pagina.Select(t => ParaDto(t)).ToList(), todos.Count);
    }

    public async Task<AreaVendaResponseDto?> ObterPorIdAsync(int id, CancellationToken ct = default)
    {
        var t = await _read.AreasVenda.AsNoTracking().FirstOrDefaultAsync(x => x.IdAreaVenda == id && x.IdFilial == _contexto.IdFilial, ct);
        if (t == null)
            return null;
        if (t.IdComissionado is { } c)
            _nomes = await _comissionados.NomesAsync(_contexto.IdFilial, new[] { c }, ct);
        return ParaDto(t);
    }

    public async Task<IReadOnlyList<CadastroLookupDto>> LookupAsync(string? texto, CancellationToken ct = default)
    {
        var query = _read.AreasVenda.AsNoTracking().Where(t => t.IdFilial == _contexto.IdFilial);
        if (!string.IsNullOrWhiteSpace(texto))
        {
            var t = texto.Trim();
            // O código exato acha também o inativo (descrição de um valor já gravado); a busca por texto, só os ativos.
            query = int.TryParse(t, out var id)
                ? query.Where(x => x.IdAreaVenda == id || (x.Ativo && x.Descricao.Contains(t)))
                : query.Where(x => x.Ativo && x.Descricao.Contains(t));
        }
        else
            query = query.Where(x => x.Ativo);
        var lista = await query.OrderBy(x => x.Descricao).ToListAsync(ct);
        return lista.Select(x => new CadastroLookupDto(x.IdAreaVenda.ToString(), x.Descricao)).ToList();
    }

    public async Task<Result<AreaVendaResponseDto>> CriarAsync(SalvarAreaVendaDto dto, CancellationToken ct = default)
    {
        var erro = await ValidarAsync(dto, ct);
        if (erro != null)
            return Result<AreaVendaResponseDto>.Fail(erro);

        var agora = DateTime.Now;
        var t = new AreaVenda
        {
            IdAreaVenda = await _sequencial.ProximoAsync(SequencialNome, SequencialTipo.Filial, ct),
            IdFilial = _contexto.IdFilial,
            IdUsuarioInclusao = _contexto.IdUsuario,
            DataInclusao = agora.Date,
            HoraInclusao = agora,
        };
        Aplicar(t, dto);
        _context.AreasVenda.Add(t);
        await _context.SaveChangesAsync(ct);
        return Result<AreaVendaResponseDto>.Ok(await DtoAsync(t, ct));
    }

    public async Task<Result<AreaVendaResponseDto>> AtualizarAsync(int id, SalvarAreaVendaDto dto, CancellationToken ct = default)
    {
        var t = await _context.AreasVenda.FirstOrDefaultAsync(x => x.IdAreaVenda == id && x.IdFilial == _contexto.IdFilial, ct);
        if (t == null)
            return Result<AreaVendaResponseDto>.Fail(new ValidationError("IdAreaVenda", $"Área de venda com ID {id} não encontrada."));

        var erro = await ValidarAsync(dto, ct);
        if (erro != null)
            return Result<AreaVendaResponseDto>.Fail(erro);

        var agora = DateTime.Now;
        Aplicar(t, dto);
        t.IdUsuarioAlteracao = _contexto.IdUsuario;
        t.DataAlteracao = agora.Date;
        t.HoraAlteracao = agora;
        await _context.SaveChangesAsync(ct);
        return Result<AreaVendaResponseDto>.Ok(await DtoAsync(t, ct));
    }

    public async Task<Result<bool>> ExcluirAsync(int id, CancellationToken ct = default)
    {
        var t = await _context.AreasVenda.FirstOrDefaultAsync(x => x.IdAreaVenda == id && x.IdFilial == _contexto.IdFilial, ct);
        if (t == null)
            return Result<bool>.Fail(new ValidationError("IdAreaVenda", $"Área de venda com ID {id} não encontrada."));

        _context.AreasVenda.Remove(t);
        try
        {
            await _context.SaveChangesAsync(ct);
        }
        catch (DbUpdateException e) when (_fk.Eh(e))
        {
            _context.ChangeTracker.Clear();
            return Result<bool>.Fail(new ValidationError("IdAreaVenda", CadastroRegras.MsgEmUso));
        }
        return Result<bool>.Ok(true);
    }

    internal static ValidationError? ValidarCampos(SalvarAreaVendaDto dto) =>
        CadastroRegras.Obrigatorio("Descricao", "Descrição", dto.Descricao)
        ?? CadastroRegras.Tamanho("Descricao", "Descrição", dto.Descricao, 100);                                   // VAL-CD-01

    private async Task<ValidationError?> ValidarAsync(SalvarAreaVendaDto dto, CancellationToken ct)
    {
        var erro = ValidarCampos(dto);
        // Guarda técnica (CadastroRegras.MsgNaoCadastrado): no legado o comissionado só vinha da consulta da filial.
        if (erro == null && dto.IdComissionado is { } c && !await _comissionados.ExisteAsync(c, _contexto.IdFilial, ct))
            erro = new ValidationError("IdComissionado", CadastroRegras.MsgNaoCadastrado("Comissionado"));
        await Task.CompletedTask;
        return erro;
    }

    private void Aplicar(AreaVenda t, SalvarAreaVendaDto dto)
    {
        t.Descricao = dto.Descricao!;
        t.Ativo = dto.Ativo;
        t.IdComissionado = dto.IdComissionado;
    }

    private async Task<AreaVendaResponseDto> DtoAsync(AreaVenda t, CancellationToken ct)
    {
        if (t.IdComissionado is { } c)
            _nomes = await _comissionados.NomesAsync(_contexto.IdFilial, new[] { c }, ct);
        await Task.CompletedTask;
        return ParaDto(t);
    }

    private AreaVendaResponseDto ParaDto(AreaVenda t) =>
        new(t.IdAreaVenda, t.Descricao, t.Ativo, t.IdComissionado, t.IdComissionado is { } c ? _nomes.GetValueOrDefault(c) : null, t.IdUsuarioInclusao, t.DataInclusao, t.HoraInclusao,
            t.IdUsuarioAlteracao, t.DataAlteracao, t.HoraAlteracao);
}
