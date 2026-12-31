using Microsoft.EntityFrameworkCore;
using Versatus.AcessoGlobal.Domain.DTOs;
using Versatus.AcessoGlobal.Domain.Entities;
using Versatus.AcessoGlobal.Infrastructure;
using Versatus.Framework.Context;
using Versatus.Framework.Validation;

namespace Versatus.AcessoGlobal.Domain.Services;

/// <summary>
/// Papel Representante da Entidade — docs/spec_entidade_representante.md v1.0. Legado: Representante.cs e a aba
/// Representante do FEntidade.cs. Usa o contexto de escrita (a mesma transação da Entidade).
/// </summary>
public class EntidadeRepresentanteService
{
    /// <summary>VAL-RP-01: a mesma mensagem do cliente (SinteticoAnaliticoLanguage 1).</summary>
    public const string MsgCategoriaSintetica = EntidadeClienteService.MsgCategoriaSintetica;
    /// <summary>RP-D3: mensagem nova (no legado, erro de FK do banco).</summary>
    public const string MsgVinculadoFornecedor = "O representante está vinculado a fornecedores e não pode ser excluído.";

    private const int Analitico = 34;

    private readonly AcessoGlobalDbContext _context;
    private readonly IContextoExecucao _contexto;

    public EntidadeRepresentanteService(AcessoGlobalDbContext context, IContextoExecucao contexto)
    {
        _context = context;
        _contexto = contexto;
    }

    protected virtual DateTime Agora() => DateTime.Now;

    /// <summary>
    /// Grava o papel com a Entidade (RP-D2). Desmarcado: exclui (OP-RP-03), salvo se ligado a fornecedor (RP-D3).
    /// Marcado: inclui (OP-RP-01) ou altera os campos que vieram (OP-RP-02). Sem erros, salva.
    /// </summary>
    public virtual async Task<List<ValidationError>> SincronizarAsync(int idEntidade, bool marcado, SalvarRepresentanteDto? dto,
        CancellationToken ct = default)
    {
        var erros = new List<ValidationError>();
        var representante = await _context.Representantes.FirstOrDefaultAsync(r => r.IdRepresentante == idEntidade, ct);
        if (!marcado)
        {
            if (representante != null)
            {
                if (await MotivoNaoExcluirAsync(idEntidade, ct) is { } motivo)
                {
                    erros.Add(new ValidationError("Representante", motivo));
                    return erros;
                }
                _context.Representantes.Remove(representante);
                await _context.SaveChangesAsync(ct);
            }
            return erros;
        }

        var novo = representante == null;
        if (!novo && dto == null)
            return erros; // RP-D2: bloco ausente não mexe no gravado

        if (dto?.IdCategoria is int idCategoria and > 0)
        {
            var tipo = await _context.Categorias.AsNoTracking().Where(c => c.IdCategoria == idCategoria)
                .Select(c => (int?)c.IdSinteticoAnalitico).FirstOrDefaultAsync(ct);
            if (tipo == null)
                erros.Add(new ValidationError("Representante.IdCategoria", CadastroRegras.MsgNaoCadastrado("Categoria")));
            else if (tipo != Analitico)
                erros.Add(new ValidationError("Representante.IdCategoria", MsgCategoriaSintetica));
        }
        if (erros.Count > 0)
            return erros;

        var agora = Agora();
        if (novo)
        {
            representante = new Representante
            {
                IdRepresentante = idEntidade,
                IdUsuarioInclusao = _contexto.IdUsuario,
                DataInclusao = agora.Date,
                HoraInclusao = agora,
            };
            _context.Representantes.Add(representante);
        }
        else
        {
            representante!.IdUsuarioAlteracao = _contexto.IdUsuario;
            representante.DataAlteracao = agora.Date;
            representante.HoraAlteracao = agora;
        }
        if (dto != null)
        {
            representante.IdCategoria = dto.IdCategoria is > 0 ? dto.IdCategoria : null;
            representante.Ativo = dto.Ativo;
        }
        await _context.SaveChangesAsync(ct);
        return erros;
    }

    /// <summary>Dados da aba (RP-D4); sem representante gravado, os padrões de um novo.</summary>
    public async Task<RepresentanteDadosDto> ObterAsync(int idEntidade, CancellationToken ct = default)
    {
        var r = await _context.Representantes.AsNoTracking().FirstOrDefaultAsync(x => x.IdRepresentante == idEntidade, ct);
        if (r == null)
            return new RepresentanteDadosDto();
        return new RepresentanteDadosDto
        {
            Existe = true,
            IdCategoria = r.IdCategoria,
            Ativo = r.Ativo,
            UsuarioInclusao = await UsuarioAsync(r.IdUsuarioInclusao, ct),
            DataInclusao = r.DataInclusao,
            HoraInclusao = r.HoraInclusao,
            UsuarioAlteracao = await UsuarioAsync(r.IdUsuarioAlteracao, ct),
            DataAlteracao = r.DataAlteracao,
            HoraAlteracao = r.HoraAlteracao,
        };
    }

    private async Task<string?> UsuarioAsync(int? id, CancellationToken ct)
    {
        if (id is not int i)
            return null;
        // Projeção só de id e nome (RV-25: o banco atual não tem GLOUSUARIO.TemaModo).
        var nome = await _context.Usuarios.AsNoTracking().Where(u => u.IdUsuario == i).Select(u => u.Nome).FirstOrDefaultAsync(ct);
        return nome == null ? i.ToString() : $"{i} - {nome}";
    }

    /// <summary>Busca do tipo `representante` do Lookup (RP-D4): código exato acha também inativo.</summary>
    public async Task<IReadOnlyList<CadastroLookupDto>> LookupAsync(string? texto, CancellationToken ct = default)
    {
        var q = from r in _context.Representantes.AsNoTracking()
                join e in _context.Entidades.AsNoTracking() on r.IdRepresentante equals e.IdEntidade
                select new { r.IdRepresentante, e.Nome, Ativo = r.Ativo && e.Ativo };
        var t = texto?.Trim() ?? string.Empty;
        if (t.Length == 0)
            q = q.Where(x => x.Ativo);
        else if (int.TryParse(t, out var id))
            q = q.Where(x => x.IdRepresentante == id || (x.Ativo && x.Nome.Contains(t)));
        else
            q = q.Where(x => x.Ativo && x.Nome.Contains(t));
        var lista = await q.OrderBy(x => x.Nome).Take(50).ToListAsync(ct);
        return lista.Select(x => new CadastroLookupDto(x.IdRepresentante.ToString(), x.Nome)).ToList();
    }

    /// <summary>RP-D3: o motivo de não excluir o representante (ligado a fornecedor), ou null.</summary>
    public async Task<string?> MotivoNaoExcluirAsync(int idEntidade, CancellationToken ct = default) =>
        await _context.FornecedoresRepresentante.AsNoTracking().AnyAsync(f => f.IdRepresentante == idEntidade, ct)
            ? MsgVinculadoFornecedor
            : null;

    /// <summary>Exclusão da Entidade: tira a linha do representante (a trava RP-D3 é conferida antes).</summary>
    public async Task ExcluirAsync(int idEntidade, CancellationToken ct = default)
    {
        var r = await _context.Representantes.FirstOrDefaultAsync(x => x.IdRepresentante == idEntidade, ct);
        if (r == null)
            return;
        _context.Representantes.Remove(r);
        await _context.SaveChangesAsync(ct);
    }
}
