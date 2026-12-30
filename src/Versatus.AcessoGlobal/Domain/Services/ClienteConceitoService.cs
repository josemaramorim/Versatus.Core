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

public interface IClienteConceitoService
{
    Task<PagedResult<ClienteConceitoResponseDto>> ListarPaginadoAsync(int page, int limit, string? search, bool? ativo, CancellationToken ct = default);
    Task<ClienteConceitoResponseDto?> ObterPorIdAsync(int id, CancellationToken ct = default);
    Task<IReadOnlyList<CadastroLookupDto>> LookupAsync(string? texto, CancellationToken ct = default);
    Task<Result<ClienteConceitoResponseDto>> CriarAsync(SalvarClienteConceitoDto dto, CancellationToken ct = default);
    Task<Result<ClienteConceitoResponseDto>> AtualizarAsync(int id, SalvarClienteConceitoDto dto, CancellationToken ct = default);
    Task<Result<bool>> ExcluirAsync(int id, CancellationToken ct = default);
}

// Origem: acesso.global/ClienteConceito.cs (auditoria; ValidarItemUnico; LimparItensVazios) e
// ClienteConceitoFormaPagamento.cs (GLOCLIENTECONCEITOTIPOFORMAPAGTO). Tela FClienteConceito, rotina 40 — no cadastro em
// grade com a extensão E9 (CG-D1). Spec: docs/spec_cadastros_cliente_grade.md v1.0.
public class ClienteConceitoService : IClienteConceitoService
{
    private const string SequencialNome = "ClienteConceito";

    /// <summary>GLOTIPOENUMERADO: pai do FormaPagtoTipo (Regra 19).</summary>
    public const int PaiFormaPagtoTipo = 121;

    /// <summary>ClienteConceito.ValidarItemUnico — texto do legado.</summary>
    public const string MsgTipoRepetido = "Este tipo de forma de pagamento já foi informado.";

    private readonly AcessoGlobalDbContext _context;
    private readonly AcessoGlobalReadDbContext _read;
    private readonly IGeradorSequencial _sequencial;
    private readonly IContextoExecucao _contexto;
    private readonly IViolacaoChaveEstrangeira _fk;

    public ClienteConceitoService(AcessoGlobalDbContext context, AcessoGlobalReadDbContext read, IGeradorSequencial sequencial,
        IContextoExecucao contexto, IViolacaoChaveEstrangeira fk)
    {
        _context = context;
        _read = read;
        _sequencial = sequencial;
        _contexto = contexto;
        _fk = fk;
    }

    public async Task<PagedResult<ClienteConceitoResponseDto>> ListarPaginadoAsync(int page, int limit, string? search, bool? ativo,
        CancellationToken ct = default)
    {
        var query = _read.ClientesConceito.AsNoTracking().Include(t => t.TiposFormaPagamento).AsQueryable();
        if (!string.IsNullOrWhiteSpace(search))
            query = query.Where(t => t.Descricao.Contains(search));
        if (ativo.HasValue)
            query = query.Where(t => t.Ativo == ativo.Value);

        // SQL Server 2008: materializa antes de paginar.
        var todos = await query.OrderBy(t => t.Descricao).ToListAsync(ct);
        if (page < 1) page = 1;
        if (limit < 1) limit = 10;
        return new PagedResult<ClienteConceitoResponseDto>(todos.Skip((page - 1) * limit).Take(limit).Select(ParaDto).ToList(), todos.Count);
    }

    public async Task<ClienteConceitoResponseDto?> ObterPorIdAsync(int id, CancellationToken ct = default)
    {
        var t = await _read.ClientesConceito.AsNoTracking().Include(x => x.TiposFormaPagamento)
            .FirstOrDefaultAsync(x => x.IdClienteConceito == id, ct);
        return t == null ? null : ParaDto(t);
    }

    public async Task<IReadOnlyList<CadastroLookupDto>> LookupAsync(string? texto, CancellationToken ct = default)
    {
        var query = _read.ClientesConceito.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(texto))
        {
            var t = texto.Trim();
            // O código exato acha também o inativo (descrição de um valor já gravado); a busca por texto, só os ativos.
            query = int.TryParse(t, out var id)
                ? query.Where(x => x.IdClienteConceito == id || (x.Ativo && x.Descricao.Contains(t)))
                : query.Where(x => x.Ativo && x.Descricao.Contains(t));
        }
        else
            query = query.Where(x => x.Ativo);
        var lista = await query.OrderBy(x => x.Descricao).ToListAsync(ct);
        return lista.Select(x => new CadastroLookupDto(x.IdClienteConceito.ToString(), x.Descricao)).ToList();
    }

    public async Task<Result<ClienteConceitoResponseDto>> CriarAsync(SalvarClienteConceitoDto dto, CancellationToken ct = default)
    {
        var erro = await ValidarAsync(dto, ct);
        if (erro != null)
            return Result<ClienteConceitoResponseDto>.Fail(erro);

        var agora = DateTime.Now;
        var t = new ClienteConceito
        {
            IdClienteConceito = await _sequencial.ProximoAsync(SequencialNome, SequencialTipo.Geral, ct),
            IdUsuarioInclusao = _contexto.IdUsuario,
            DataInclusao = agora.Date,
            HoraInclusao = agora,
        };
        Aplicar(t, dto);
        _context.ClientesConceito.Add(t);
        await _context.SaveChangesAsync(ct);
        return Result<ClienteConceitoResponseDto>.Ok(ParaDto(t));
    }

    public async Task<Result<ClienteConceitoResponseDto>> AtualizarAsync(int id, SalvarClienteConceitoDto dto, CancellationToken ct = default)
    {
        var t = await _context.ClientesConceito.Include(x => x.TiposFormaPagamento).FirstOrDefaultAsync(x => x.IdClienteConceito == id, ct);
        if (t == null)
            return Result<ClienteConceitoResponseDto>.Fail(new ValidationError("IdClienteConceito", $"Conceito do cliente com ID {id} não encontrado."));

        var erro = await ValidarAsync(dto, ct);
        if (erro != null)
            return Result<ClienteConceitoResponseDto>.Fail(erro);

        var agora = DateTime.Now;
        Aplicar(t, dto);
        t.IdUsuarioAlteracao = _contexto.IdUsuario;
        t.DataAlteracao = agora.Date;
        t.HoraAlteracao = agora;
        await _context.SaveChangesAsync(ct);
        return Result<ClienteConceitoResponseDto>.Ok(ParaDto(t));
    }

    public async Task<Result<bool>> ExcluirAsync(int id, CancellationToken ct = default)
    {
        var t = await _context.ClientesConceito.Include(x => x.TiposFormaPagamento).FirstOrDefaultAsync(x => x.IdClienteConceito == id, ct);
        if (t == null)
            return Result<bool>.Fail(new ValidationError("IdClienteConceito", $"Conceito do cliente com ID {id} não encontrado."));

        // Os tipos são do conceito: saem com ele (persistência da lista filha do legado).
        _context.ClientesConceitoTipoFormaPagamento.RemoveRange(t.TiposFormaPagamento);
        _context.ClientesConceito.Remove(t);
        try
        {
            await _context.SaveChangesAsync(ct);
        }
        catch (DbUpdateException e) when (_fk.Eh(e))
        {
            _context.ChangeTracker.Clear();
            return Result<bool>.Fail(new ValidationError("IdClienteConceito", CadastroRegras.MsgEmUso));
        }
        return Result<bool>.Ok(true);
    }

    /// <summary>LimparItensVazios: as linhas sem tipo (0) saem antes de gravar.</summary>
    internal static IReadOnlyList<int> TiposInformados(SalvarClienteConceitoDto dto) =>
        (dto.TiposFormaPagamento ?? Array.Empty<int>()).Where(x => x != 0).ToList();

    internal static ValidationError? ValidarCampos(SalvarClienteConceitoDto dto)
    {
        var erro = CadastroRegras.Obrigatorio("Descricao", "Descrição", dto.Descricao)
            ?? CadastroRegras.Tamanho("Descricao", "Descrição", dto.Descricao, 30);                       // VAL-CD-01
        if (erro != null)
            return erro;
        var tipos = TiposInformados(dto);
        // ValidarItemUnico (ED-D3 vale aqui também: compara com todos os tipos da lista).
        return tipos.Distinct().Count() != tipos.Count ? new ValidationError("TiposFormaPagamento", MsgTipoRepetido) : null;
    }

    private async Task<ValidationError?> ValidarAsync(SalvarClienteConceitoDto dto, CancellationToken ct)
    {
        var erro = ValidarCampos(dto);
        if (erro != null)
            return erro;
        // Regra 19: só códigos filhos de 121 no GLOTIPOENUMERADO (FK do banco).
        var tipos = TiposInformados(dto);
        if (tipos.Count == 0)
            return null;
        var validos = await _read.TiposEnumerados.AsNoTracking()
            .Where(e => e.IdTipoEnumeradoPai == PaiFormaPagtoTipo && tipos.Contains(e.IdTipoEnumerado))
            .Select(e => e.IdTipoEnumerado).ToListAsync(ct);
        var invalido = tipos.FirstOrDefault(x => !validos.Contains(x));
        return invalido != 0
            ? new ValidationError("TiposFormaPagamento", $"Código de tipo de forma de pagamento inválido: {invalido}.")
            : null;
    }

    private void Aplicar(ClienteConceito t, SalvarClienteConceitoDto dto)
    {
        t.Descricao = dto.Descricao!;
        t.Ativo = dto.Ativo;
        var tipos = TiposInformados(dto);
        var sair = t.TiposFormaPagamento.Where(i => !tipos.Contains(i.IdTipoFormaPagamento)).ToList();
        foreach (var i in sair)
        {
            t.TiposFormaPagamento.Remove(i);
            _context.ClientesConceitoTipoFormaPagamento.Remove(i);
        }
        foreach (var tipo in tipos.Where(x => t.TiposFormaPagamento.All(i => i.IdTipoFormaPagamento != x)))
            t.TiposFormaPagamento.Add(new ClienteConceitoTipoFormaPagamento { IdClienteConceito = t.IdClienteConceito, IdTipoFormaPagamento = tipo });
    }

    private static ClienteConceitoResponseDto ParaDto(ClienteConceito t) =>
        new(t.IdClienteConceito, t.Descricao, t.Ativo, t.TiposFormaPagamento.Select(i => i.IdTipoFormaPagamento).OrderBy(x => x).ToList(),
            t.IdUsuarioInclusao, t.DataInclusao, t.HoraInclusao, t.IdUsuarioAlteracao, t.DataAlteracao, t.HoraAlteracao);
}
