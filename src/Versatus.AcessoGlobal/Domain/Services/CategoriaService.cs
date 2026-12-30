using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Versatus.AcessoGlobal.Domain.Classification;
using Versatus.AcessoGlobal.Domain.DTOs;
using Versatus.AcessoGlobal.Infrastructure;
using Versatus.Framework.Context;
using Versatus.Framework.Pagination;
using Versatus.Framework.Sequences;
using Versatus.Framework.Validation;

namespace Versatus.AcessoGlobal.Domain.Services;

public interface ICategoriaService
{
    Task<PagedResult<CategoriaResponseDto>> ListarPaginadoAsync(int page, int limit, string? search, bool? ativo, CancellationToken ct = default);
    Task<CategoriaResponseDto?> ObterPorIdAsync(int id, CancellationToken ct = default);
    Task<IReadOnlyList<CadastroLookupDto>> LookupAsync(string? texto, CancellationToken ct = default);
    Task<Result<CategoriaResponseDto>> CriarAsync(SalvarCategoriaDto dto, CancellationToken ct = default);
    Task<Result<CategoriaResponseDto>> AtualizarAsync(int id, SalvarCategoriaDto dto, CancellationToken ct = default);
    Task<Result<bool>> ExcluirAsync(int id, CancellationToken ct = default);
}

/// <summary>
/// A categoria analítica já foi usada no sistema (ValidarTipoAnalitico do legado): GLOCLIENTE, GLOFORNECEDOR,
/// GLOCOMISSIONADO (da filial), GLOTRANSPORTADORA e GLOINSTITUICAOFINANCEIRA.
/// </summary>
public interface ICategoriaUso
{
    Task<bool> UsadaAsync(int idCategoria, int idFilial, CancellationToken ct = default);
}

// Origem: acesso.global/Categoria.cs (Validate, setter de IdCategoriaPai, OnBeforeExecutarPersistir) e
// View/ValidacaoSinteticoAnalitico.cs; tela FCategoria (Tipo travado fora da inclusão). Rotina 9, no cadastro em grade
// (CT-D1). Spec: docs/spec_cadastro_categoria.md v1.0 — VAL-CT-01..06, OP-CT-01, OP-CD-01.
public class CategoriaService : ICategoriaService
{
    private const string SequencialNome = "Categoria";

    /// <summary>GLOTIPOENUMERADO: pai do SinteticoAnalitico (Regra 19).</summary>
    public const int PaiSinteticoAnalitico = 32;
    public const int Sintetico = 33;
    public const int Analitico = 34;

    /// <summary>ObjetoNegocioMensagem.ContaPaiAnalitica (ControleErro.cs).</summary>
    public const string MsgPaiAnalitico = "A conta informada é analítica e não pode ser usada como conta pai.";

    /// <summary>ObjetoNegocioMensagem.ContaSinteticaJaUtilizada (ControleErro.cs).</summary>
    public const string MsgSinteticaJaUtilizada =
        "Esta conta já é utilizada como conta pai em outras contas e não \r\n pode ter os valores Conta Pai e Extenso alterados.";

    /// <summary>SinteticoAnaliticoLanguage item 2.</summary>
    public const string MsgSinteticoParaAnalitico =
        "Categoria não pode ser alterado de 'sintético' para 'analítico', pois já foi utilizado como agrupador neste cadastro.";

    /// <summary>SinteticoAnaliticoLanguage item 3.</summary>
    public const string MsgAnaliticoParaSintetico =
        "Categoria não pode ser alterado de 'analítico' para 'sintético', pois já foi utilizado no sistema.";

    /// <summary>ValidarIdPai — texto do legado, como está.</summary>
    public static string MsgPaiIgual(int idPai, int id) => $"O IdCategoria pai '{idPai}' informado deve diferente do IdCategoria ({id}).";

    private readonly AcessoGlobalDbContext _context;
    private readonly AcessoGlobalReadDbContext _read;
    private readonly IGeradorSequencial _sequencial;
    private readonly IContextoExecucao _contexto;
    private readonly IViolacaoChaveEstrangeira _fk;
    private readonly ICategoriaUso _uso;

    public CategoriaService(AcessoGlobalDbContext context, AcessoGlobalReadDbContext read, IGeradorSequencial sequencial,
        IContextoExecucao contexto, IViolacaoChaveEstrangeira fk, ICategoriaUso uso)
    {
        _context = context;
        _read = read;
        _sequencial = sequencial;
        _contexto = contexto;
        _fk = fk;
        _uso = uso;
    }

    public async Task<PagedResult<CategoriaResponseDto>> ListarPaginadoAsync(int page, int limit, string? search, bool? ativo,
        CancellationToken ct = default)
    {
        var query = _read.Categorias.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(search))
            query = query.Where(t => t.Descricao.Contains(search));
        if (ativo.HasValue)
            query = query.Where(t => t.Ativo == ativo.Value);

        // SQL Server 2008: materializa antes de paginar.
        var todos = await query.OrderBy(t => t.Descricao).ToListAsync(ct);
        if (page < 1) page = 1;
        if (limit < 1) limit = 10;
        var pagina = todos.Skip((page - 1) * limit).Take(limit).ToList();
        var pais = await DescricoesAsync(pagina.Select(t => t.IdCategoriaPai), ct);
        return new PagedResult<CategoriaResponseDto>(pagina.Select(t => ParaDto(t, pais)).ToList(), todos.Count);
    }

    public async Task<CategoriaResponseDto?> ObterPorIdAsync(int id, CancellationToken ct = default)
    {
        var t = await _read.Categorias.AsNoTracking().FirstOrDefaultAsync(x => x.IdCategoria == id, ct);
        return t == null ? null : ParaDto(t, await DescricoesAsync(new[] { t.IdCategoriaPai }, ct));
    }

    public async Task<IReadOnlyList<CadastroLookupDto>> LookupAsync(string? texto, CancellationToken ct = default)
    {
        var query = _read.Categorias.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(texto))
        {
            var t = texto.Trim();
            // O código exato acha também a inativa (descrição de um valor já gravado); a busca por texto, só as ativas.
            query = int.TryParse(t, out var id)
                ? query.Where(x => x.IdCategoria == id || (x.Ativo && x.Descricao.Contains(t)))
                : query.Where(x => x.Ativo && x.Descricao.Contains(t));
        }
        else
            query = query.Where(x => x.Ativo);
        var lista = await query.OrderBy(x => x.Descricao).ToListAsync(ct);
        return lista.Select(x => new CadastroLookupDto(x.IdCategoria.ToString(), x.Descricao)).ToList();
    }

    public async Task<Result<CategoriaResponseDto>> CriarAsync(SalvarCategoriaDto dto, CancellationToken ct = default)
    {
        var erro = await ValidarAsync(null, dto, ct);
        if (erro != null)
            return Result<CategoriaResponseDto>.Fail(erro);

        var agora = DateTime.Now;
        var t = new Categoria
        {
            IdCategoria = await _sequencial.ProximoAsync(SequencialNome, SequencialTipo.Geral, ct),
            IdUsuarioInclusao = _contexto.IdUsuario,                                                       // OP-CT-01
            DataInclusao = agora.Date,
            HoraInclusao = agora,
        };
        Aplicar(t, dto);
        _context.Categorias.Add(t);
        await _context.SaveChangesAsync(ct);
        return Result<CategoriaResponseDto>.Ok(ParaDto(t, await DescricoesAsync(new[] { t.IdCategoriaPai }, ct)));
    }

    public async Task<Result<CategoriaResponseDto>> AtualizarAsync(int id, SalvarCategoriaDto dto, CancellationToken ct = default)
    {
        var t = await _context.Categorias.FirstOrDefaultAsync(x => x.IdCategoria == id, ct);
        if (t == null)
            return Result<CategoriaResponseDto>.Fail(new ValidationError("IdCategoria", $"Categoria com ID {id} não encontrada."));

        var erro = await ValidarAsync(t, dto, ct);
        if (erro != null)
            return Result<CategoriaResponseDto>.Fail(erro);

        var agora = DateTime.Now;
        Aplicar(t, dto);
        t.IdUsuarioAlteracao = _contexto.IdUsuario;                                                         // OP-CT-01
        t.DataAlteracao = agora.Date;
        t.HoraAlteracao = agora;
        await _context.SaveChangesAsync(ct);
        return Result<CategoriaResponseDto>.Ok(ParaDto(t, await DescricoesAsync(new[] { t.IdCategoriaPai }, ct)));
    }

    public async Task<Result<bool>> ExcluirAsync(int id, CancellationToken ct = default)
    {
        var t = await _context.Categorias.FirstOrDefaultAsync(x => x.IdCategoria == id, ct);
        if (t == null)
            return Result<bool>.Fail(new ValidationError("IdCategoria", $"Categoria com ID {id} não encontrada."));

        _context.Categorias.Remove(t);
        try
        {
            await _context.SaveChangesAsync(ct);                                                           // OP-CD-01
        }
        catch (DbUpdateException e) when (_fk.Eh(e))
        {
            _context.ChangeTracker.Clear();
            return Result<bool>.Fail(new ValidationError("IdCategoria", CadastroRegras.MsgEmUso));
        }
        return Result<bool>.Ok(true);
    }

    /// <summary>Tipo vazio vale Analítica (construtor do legado); outro valor precisa ser 33 ou 34 (Regra 19).</summary>
    internal static int? TipoInformado(SalvarCategoriaDto dto) => dto.IdSinteticoAnalitico ?? Analitico;

    /// <param name="atual">A categoria gravada, ou null na inclusão (IsPersisted do legado).</param>
    private async Task<ValidationError?> ValidarAsync(Categoria? atual, SalvarCategoriaDto dto, CancellationToken ct)
    {
        var erro = CadastroRegras.Obrigatorio("Descricao", "Descrição", dto.Descricao)                     // VAL-CT-01
            ?? CadastroRegras.Tamanho("Descricao", "Descrição", dto.Descricao, 20);                         // VAL-CD-01
        if (erro != null)
            return erro;

        var tipo = TipoInformado(dto)!.Value;
        if (tipo != Sintetico && tipo != Analitico
            || !await _read.TiposEnumerados.AsNoTracking().AnyAsync(e => e.IdTipoEnumerado == tipo && e.IdTipoEnumeradoPai == PaiSinteticoAnalitico, ct))
            return new ValidationError("IdSinteticoAnalitico", CadastroRegras.MsgObrigatorio("Tipo"));

        // Setter de IdCategoriaPai: as regras do pai só rodam quando ele muda, e o pai vazio passa sempre.
        var paiMudou = atual == null ? dto.IdCategoriaPai != null : dto.IdCategoriaPai != atual.IdCategoriaPai;
        if (paiMudou && dto.IdCategoriaPai is { } idPai)
        {
            if (atual != null && idPai == atual.IdCategoria)                                                // VAL-CT-02
                return new ValidationError("IdCategoriaPai", MsgPaiIgual(idPai, atual.IdCategoria));
            var pai = await _read.Categorias.AsNoTracking().FirstOrDefaultAsync(c => c.IdCategoria == idPai, ct);
            if (pai == null)
                return new ValidationError("IdCategoriaPai", CadastroRegras.MsgNaoCadastrado("Categoria pai"));
            // VAL-CT-04 (CT-D3): a própria categoria sintética que já agrupa outras não troca o pai.
            if (atual != null && tipo == Sintetico && await TemFilhasAsync(atual.IdCategoria, ct))
                return new ValidationError("IdCategoriaPai", MsgSinteticaJaUtilizada);
            if (pai.IdSinteticoAnalitico == Analitico)                                                       // VAL-CT-03
                return new ValidationError("IdCategoriaPai", MsgPaiAnalitico);
        }

        // Validate → ValidarAlteracaoSinteticoAnalitico (CT-D2): a tela trava o Tipo; o servidor confere a troca.
        if (atual != null && atual.IdSinteticoAnalitico != tipo)
        {
            if (atual.IdSinteticoAnalitico == Sintetico && tipo == Analitico)
            {
                if (await TemFilhasAsync(atual.IdCategoria, ct))                                             // VAL-CT-05
                    return new ValidationError("IdSinteticoAnalitico", MsgSinteticoParaAnalitico);
            }
            else if (await _uso.UsadaAsync(atual.IdCategoria, _contexto.IdFilial, ct))                      // VAL-CT-06
                return new ValidationError("IdSinteticoAnalitico", MsgAnaliticoParaSintetico);
        }
        return null;
    }

    private Task<bool> TemFilhasAsync(int id, CancellationToken ct) =>
        _read.Categorias.AsNoTracking().AnyAsync(c => c.IdCategoriaPai == id, ct);

    private async Task<IReadOnlyDictionary<int, string>> DescricoesAsync(IEnumerable<int?> ids, CancellationToken ct)
    {
        var lista = ids.Where(x => x != null).Select(x => x!.Value).Distinct().ToList();
        if (lista.Count == 0)
            return new Dictionary<int, string>();
        return await _read.Categorias.AsNoTracking().Where(c => lista.Contains(c.IdCategoria))
            .ToDictionaryAsync(c => c.IdCategoria, c => c.Descricao, ct);
    }

    private static void Aplicar(Categoria t, SalvarCategoriaDto dto)
    {
        t.Descricao = dto.Descricao!;
        t.Ativo = dto.Ativo;
        t.IdCategoriaPai = dto.IdCategoriaPai;
        t.IdSinteticoAnalitico = TipoInformado(dto)!.Value;
    }

    private static CategoriaResponseDto ParaDto(Categoria t, IReadOnlyDictionary<int, string> pais) =>
        new(t.IdCategoria, t.Descricao, t.Ativo, t.IdCategoriaPai,
            t.IdCategoriaPai is { } p ? pais.GetValueOrDefault(p) : null, t.IdSinteticoAnalitico,
            t.IdUsuarioInclusao, t.DataInclusao, t.HoraInclusao, t.IdUsuarioAlteracao, t.DataAlteracao, t.HoraAlteracao);
}
