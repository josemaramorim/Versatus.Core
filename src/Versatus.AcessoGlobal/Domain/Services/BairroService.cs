using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Versatus.AcessoGlobal.Domain.DTOs;
using Versatus.AcessoGlobal.Domain.Location;
using Versatus.AcessoGlobal.Infrastructure;
using Versatus.Framework.Context;
using Versatus.Framework.Pagination;
using Versatus.Framework.Sequences;
using Versatus.Framework.Validation;

namespace Versatus.AcessoGlobal.Domain.Services;

public interface IBairroService
{
    Task<PagedResult<BairroResponseDto>> ListarPaginadoAsync(int page, int limit, string? search, bool? ativo, int? idCidade,
        CancellationToken ct = default);
    Task<BairroResponseDto?> ObterPorIdAsync(int id, CancellationToken ct = default);
    Task<IReadOnlyList<CadastroLookupDto>> LookupAsync(string? texto, int? idCidade, CancellationToken ct = default);
    Task<Result<BairroResponseDto>> CriarAsync(SalvarBairroDto dto, CancellationToken ct = default);
    Task<Result<BairroResponseDto>> AtualizarAsync(int id, SalvarBairroDto dto, CancellationToken ct = default);
    Task<Result<bool>> ExcluirAsync(int id, CancellationToken ct = default);
}

// Origem: acesso.global/Bairro.cs (OnBeforeExecutarPersistir:66-82, Validate:87-91, ValidarBairro:96-121,
// Descricao:195-209, Uf:378-388, PermiteAlterarBairro:436-448), Consulta/BairroConsulta.cs (vwlBairro) e FBairro.cs.
// Rotina 8. Spec: docs/spec_cadastro_cidade_bairro.md v1.0 — VAL-BA-01..04, OP-BA-01..04, OP-CD-01.
public class BairroService : IBairroService
{
    public const string MsgDescricaoMinimo = "Deve ser informado no mínimo 2 caracteres para descrição do bairro.";
    public const string MsgBairroCadastrado = "O bairro/cidade ({0}/{1}) informado já foi cadastrado. Verifique.";
    private const string SequencialNome = "Bairro";
    private const int LimiteLookup = 50;

    private readonly AcessoGlobalDbContext _context;
    private readonly AcessoGlobalReadDbContext _read;
    private readonly IGeradorSequencial _sequencial;
    private readonly IContextoExecucao _contexto;
    private readonly IViolacaoChaveEstrangeira _fk;

    public BairroService(AcessoGlobalDbContext context, AcessoGlobalReadDbContext read, IGeradorSequencial sequencial,
        IContextoExecucao contexto, IViolacaoChaveEstrangeira fk)
    {
        _context = context;
        _read = read;
        _sequencial = sequencial;
        _contexto = contexto;
        _fk = fk;
    }

    public async Task<PagedResult<BairroResponseDto>> ListarPaginadoAsync(int page, int limit, string? search, bool? ativo,
        int? idCidade, CancellationToken ct = default)
    {
        var query = _read.Bairros.AsNoTracking().Include(b => b.Cidade).AsQueryable();
        if (!string.IsNullOrWhiteSpace(search))
            query = query.Where(b => b.Descricao.Contains(search));
        if (ativo.HasValue)
            query = query.Where(b => b.Ativo == ativo.Value);
        if (idCidade is > 0)
            query = query.Where(b => b.IdCidade == idCidade.Value);

        // SQL Server 2008: materializa antes de paginar.
        var todos = await query.OrderBy(b => b.Descricao).ThenBy(b => b.IdBairro).ToListAsync(ct);
        if (page < 1) page = 1;
        if (limit < 1) limit = 10;
        return new PagedResult<BairroResponseDto>(todos.Skip((page - 1) * limit).Take(limit).Select(ParaDto).ToList(), todos.Count);
    }

    public async Task<BairroResponseDto?> ObterPorIdAsync(int id, CancellationToken ct = default)
    {
        var b = await _read.Bairros.AsNoTracking().Include(x => x.Cidade).FirstOrDefaultAsync(x => x.IdBairro == id, ct);
        return b == null ? null : ParaDto(b);
    }

    /// <summary>A descrição mostra a cidade e a UF (como a vwlBairro do Localizar): o mesmo bairro existe em muitas cidades.</summary>
    public async Task<IReadOnlyList<CadastroLookupDto>> LookupAsync(string? texto, int? idCidade, CancellationToken ct = default)
    {
        var query = _read.Bairros.AsNoTracking().Include(b => b.Cidade).Where(b => b.Ativo);
        if (idCidade is > 0)
            query = query.Where(b => b.IdCidade == idCidade.Value);
        if (!string.IsNullOrWhiteSpace(texto))
        {
            var t = texto.Trim();
            query = int.TryParse(t, out var id)
                ? query.Where(b => b.IdBairro == id || b.Descricao.Contains(t))
                : query.Where(b => b.Descricao.Contains(t));
        }
        var lista = await query.OrderBy(b => b.Descricao).ThenBy(b => b.IdBairro).ToListAsync(ct);
        return lista.Take(LimiteLookup)
            .Select(b => new CadastroLookupDto(b.IdBairro.ToString(), DescricaoLookup(b.Descricao, b.Cidade?.Descricao, b.Cidade?.Uf)))
            .ToList();
    }

    public static string DescricaoLookup(string bairro, string? cidade, string? uf) =>
        cidade == null ? bairro : $"{bairro} - {cidade}/{uf}";

    public async Task<Result<BairroResponseDto>> CriarAsync(SalvarBairroDto dto, CancellationToken ct = default)
    {
        var b = new Bairro();
        Aplicar(b, dto);
        var erro = await ValidarAsync(b, ct);
        if (erro != null)
            return Result<BairroResponseDto>.Fail(erro);

        var agora = DateTime.Now;
        b.IdBairro = await _sequencial.ProximoAsync(SequencialNome, SequencialTipo.Geral, ct);
        b.IdUsuarioInclusao = _contexto.IdUsuario;
        b.DataInclusao = agora.Date;
        b.HoraInclusao = agora;
        _context.Bairros.Add(b);
        await _context.SaveChangesAsync(ct);
        return await ObterOuDtoAsync(b, ct);
    }

    public async Task<Result<BairroResponseDto>> AtualizarAsync(int id, SalvarBairroDto dto, CancellationToken ct = default)
    {
        var b = await _context.Bairros.FirstOrDefaultAsync(x => x.IdBairro == id, ct);
        if (b == null)
            return Result<BairroResponseDto>.Fail(new ValidationError("IdBairro", $"Bairro com ID {id} não encontrado."));
        if (!CadastroRegras.PermiteAlterar(b.Sistema, _contexto.IdUsuario))                          // OP-BA-03
            return Result<BairroResponseDto>.Fail(new ValidationError("Sistema", CadastroRegras.MsgRegistroSistema));

        Aplicar(b, dto);
        var erro = await ValidarAsync(b, ct);
        if (erro != null)
        {
            _context.ChangeTracker.Clear();
            return Result<BairroResponseDto>.Fail(erro);
        }

        var agora = DateTime.Now;
        b.IdUsuarioAlteracao = _contexto.IdUsuario;
        b.DataAlteracao = agora.Date;
        b.HoraAlteracao = agora;
        await _context.SaveChangesAsync(ct);
        return await ObterOuDtoAsync(b, ct);
    }

    public async Task<Result<bool>> ExcluirAsync(int id, CancellationToken ct = default)
    {
        var b = await _context.Bairros.FirstOrDefaultAsync(x => x.IdBairro == id, ct);
        if (b == null)
            return Result<bool>.Fail(new ValidationError("IdBairro", $"Bairro com ID {id} não encontrado."));
        if (!CadastroRegras.PermiteAlterar(b.Sistema, _contexto.IdUsuario))                          // OP-BA-03
            return Result<bool>.Fail(new ValidationError("Sistema", CadastroRegras.MsgRegistroSistema));

        _context.Bairros.Remove(b);
        try
        {
            await _context.SaveChangesAsync(ct);
        }
        catch (DbUpdateException e) when (_fk.Eh(e))
        {
            _context.ChangeTracker.Clear();
            return Result<bool>.Fail(new ValidationError("IdBairro", CadastroRegras.MsgEmUso));           // OP-CD-01
        }
        return Result<bool>.Ok(true);
    }

    /// <summary>Setter Descricao do legado: sem espaços nas pontas (OP-BA-01).</summary>
    internal static void Aplicar(Bairro b, SalvarBairroDto dto)
    {
        b.Descricao = (dto.Descricao ?? "").Trim();
        b.IdCidade = dto.IdCidade ?? 0;
        b.Ativo = dto.Ativo;
    }

    /// <summary>
    /// Base.Validate (obrigatório e tamanho) e ValidarBairro, na ordem; o primeiro erro interrompe. <paramref name="cidadeNova"/>:
    /// a cidade do cadastro rápido, ainda não gravada (CR-D1) — não tem bairros, então não há repetição a conferir.
    /// </summary>
    internal async Task<ValidationError?> ValidarAsync(Bairro b, CancellationToken ct, Cidade? cidadeNova = null)
    {
        var erro = CadastroRegras.Obrigatorio("Descricao", "Descrição", b.Descricao)                      // VAL-BA-01/02
            ?? CadastroRegras.Tamanho("Descricao", "Descrição", b.Descricao, 100)
            ?? (cidadeNova == null && b.IdCidade <= 0 ? new ValidationError("IdCidade", CadastroRegras.MsgObrigatorio("Cidade")) : null);
        if (erro != null)
            return erro;

        if (cidadeNova != null)
            return TextoLegado.ReplaceClearString(b.Descricao, true, true, true).Length < 2
                ? new ValidationError("Descricao", MsgDescricaoMinimo)                                    // VAL-BA-03
                : null;

        var cidade = await _read.Cidades.AsNoTracking().FirstOrDefaultAsync(c => c.IdCidade == b.IdCidade, ct);
        if (cidade == null)
            return new ValidationError("IdCidade", CadastroRegras.MsgNaoCadastrado("Cidade"));

        if (TextoLegado.ReplaceClearString(b.Descricao, true, true, true).Length < 2)
            return new ValidationError("Descricao", MsgDescricaoMinimo);                                  // VAL-BA-03

        var repetido = await _read.Bairros.AsNoTracking()
            .AnyAsync(x => x.Descricao == b.Descricao && x.IdCidade == b.IdCidade && x.IdBairro != b.IdBairro, ct);
        if (repetido)
            return new ValidationError("Descricao", string.Format(MsgBairroCadastrado, b.Descricao, cidade.Descricao)); // VAL-BA-04
        return null;
    }

    private async Task<Result<BairroResponseDto>> ObterOuDtoAsync(Bairro b, CancellationToken ct) =>
        Result<BairroResponseDto>.Ok(await ObterPorIdAsync(b.IdBairro, ct) ?? ParaDto(b));

    private BairroResponseDto ParaDto(Bairro b) =>
        new(b.IdBairro, b.Descricao, b.IdCidade, b.Cidade?.Descricao, b.Cidade?.Uf, b.Ativo, b.Sistema,
            CadastroRegras.PermiteAlterar(b.Sistema, _contexto.IdUsuario),
            b.IdUsuarioInclusao, b.DataInclusao, b.HoraInclusao, b.IdUsuarioAlteracao, b.DataAlteracao, b.HoraAlteracao);
}
