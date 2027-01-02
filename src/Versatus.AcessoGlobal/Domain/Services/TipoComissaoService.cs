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

// Origem: acesso.global/TipoComissao.cs (construtor:38-42, Validate:71-77, OnBeforeExecutarPersistir:82-98, setters dos
// percentuais:205-268, GetLangBaseItems:392), acesso.global/TipoComissaoRegra.cs (RetornarValorBinario:96-143,
// ValidarFiltroRegraComissao:565-574), cliente/aplicativo.acesso.global/FTipoComissao.cs (BeforeAction:365-375,
// Iniciar:387-391) e FTipoRegraComissao.cs (buttonOk_Click:23-34). Spec: docs/spec_ftipocomissao.md v1.0.
public class TipoComissaoService
{
    public const string Tabela = "GLOTIPOCOMISSAO";
    public const string TabelaRegras = "GLOTIPOCOMISSAOREGRA";
    public const string ParCalculoComissao = "CalculoComissao";

    /// <summary>TipoCalculoComissao (grupo 895).</summary>
    public const int CalculoSimples = 896;
    public const int CalculoIntermediario = 897;
    public const int CalculoAvancado = 898;

    public const string MsgDescricaoObrigatoria = "O campo Descrição é obrigatório";                              // TC-05
    public const string MsgValorForaFaixa = "Valor inválido.\r\nValor fora da faixa permitida.";                    // TC-02
    public const string MsgSoma = "A soma dos percentuais deve ser igual a 100%.";                                  // TC-03
    public const string MsgFiltroRegra = "Deve ser marcado opção do filtro da regra de comissão.";                  // TR-02
    public const string MsgEmUso =                                                                                  // TC-D7
        "O tipo de comissão está vinculado a comissionados ou regras de comissão e não pode ser excluído.";
    public const string AvisoCalculo =                                                                              // TC-08
        "O tipo de comissão somente pode ser executado se estiver configurado no parâmetro por filial, o tipo de cálculo de comissão para 'Avançado ou Intermediário'. Verifique.";

    public const int TamanhoDescricao = 100;

    private const string Sequencial = "TipoComissao";
    private const string SequencialRegra = "TipoComissaoRegra";

    private readonly AcessoGlobalDbContext _context;
    private readonly AcessoGlobalReadDbContext _read;
    private readonly IGeradorSequencial _gerador;
    private readonly ITabelaReferencias _referencias;
    private readonly IParametroRepository _parametros;
    private readonly IContextoExecucao _contexto;

    public TipoComissaoService(AcessoGlobalDbContext context, AcessoGlobalReadDbContext read, IGeradorSequencial gerador,
        ITabelaReferencias referencias, IParametroRepository parametros, IContextoExecucao contexto)
    {
        _context = context;
        _read = read;
        _gerador = gerador;
        _referencias = referencias;
        _parametros = parametros;
        _contexto = contexto;
    }

    protected virtual DateTime Agora() => DateTime.Now;

    public async Task<PagedResult<TipoComissaoResponseDto>> ListarPaginadoAsync(int page, int limit, string? search, bool? ativo,
        CancellationToken ct = default)
    {
        var query = _read.TiposComissao.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(search))
            query = query.Where(t => t.Descricao.Contains(search));
        if (ativo.HasValue)
            query = query.Where(t => t.Ativo == ativo.Value);

        // SQL Server 2008: materializa antes de paginar.
        var todos = await query.OrderBy(t => t.Descricao).ToListAsync(ct);
        if (page < 1) page = 1;
        if (limit < 1) limit = 10;
        var pagina = todos.Skip((page - 1) * limit).Take(limit).Select(t => ParaDto(t, null, null, new())).ToList();
        return new PagedResult<TipoComissaoResponseDto>(pagina, todos.Count);
    }

    public async Task<TipoComissaoResponseDto?> ObterPorIdAsync(int id, CancellationToken ct = default)
    {
        var t = await _read.TiposComissao.AsNoTracking().FirstOrDefaultAsync(x => x.IdTipoComissao == id, ct);
        return t == null ? null : await ParaDtoCompletoAsync(t, null, ct);
    }

    /// <summary>TC-D8: só os ativos; o código exato acha também o inativo.</summary>
    public async Task<IReadOnlyList<CadastroLookupDto>> LookupAsync(string? texto, CancellationToken ct = default)
    {
        var termo = texto?.Trim() ?? string.Empty;
        var query = _read.TiposComissao.AsNoTracking();
        query = int.TryParse(termo, out var id)
            ? query.Where(t => t.IdTipoComissao == id || (t.Ativo && t.Descricao.Contains(termo)))
            : query.Where(t => t.Ativo && (termo == "" || t.Descricao.Contains(termo)));
        var lista = await query.OrderBy(t => t.Descricao).ToListAsync(ct);
        return lista.Select(t => new CadastroLookupDto(t.IdTipoComissao.ToString(), t.Descricao)).ToList();
    }

    /// <summary>TC-07: a aba Tipo regra só aparece com CalculoComissao = Avançado.</summary>
    public async Task<TipoComissaoContextoDto> ContextoAsync(CancellationToken ct = default)
    {
        var calculo = await CalculoComissaoAsync(ct);
        return new TipoComissaoContextoDto(calculo, calculo == CalculoAvancado);
    }

    public async Task<Result<TipoComissaoResponseDto>> CriarAsync(SalvarTipoComissaoDto dto, CancellationToken ct = default)
    {
        var erros = Validar(dto);
        if (erros.Count > 0)
            return Result<TipoComissaoResponseDto>.Fail(erros.ToArray());

        var agora = Agora();
        var t = new TipoComissao
        {
            IdTipoComissao = await _gerador.ProximoAsync(Sequencial, SequencialTipo.Geral, ct),
            IdUsuarioInclusao = _contexto.IdUsuario,
            DataInclusao = agora.Date,
            HoraInclusao = agora,
        };
        Aplicar(t, dto);
        _context.TiposComissao.Add(t);
        await SincronizarRegrasAsync(t.IdTipoComissao, dto.Regras, ct);
        await _context.SaveChangesAsync(ct);

        return Result<TipoComissaoResponseDto>.Ok(await ParaDtoCompletoAsync(t, await AvisoAsync(ct), ct));
    }

    public async Task<Result<TipoComissaoResponseDto>> AtualizarAsync(int id, SalvarTipoComissaoDto dto, CancellationToken ct = default)
    {
        var t = await _context.TiposComissao.FirstOrDefaultAsync(x => x.IdTipoComissao == id, ct);
        if (t == null)
            return Result<TipoComissaoResponseDto>.Fail(
                new ValidationError("IdTipoComissao", $"Tipo de comissão com ID {id} não encontrado."));

        var erros = Validar(dto);
        if (erros.Count > 0)
            return Result<TipoComissaoResponseDto>.Fail(erros.ToArray());

        var agora = Agora();
        t.IdUsuarioAlteracao = _contexto.IdUsuario;
        t.DataAlteracao = agora.Date;
        t.HoraAlteracao = agora;
        Aplicar(t, dto);
        await SincronizarRegrasAsync(id, dto.Regras, ct);
        await _context.SaveChangesAsync(ct);

        return Result<TipoComissaoResponseDto>.Ok(await ParaDtoCompletoAsync(t, await AvisoAsync(ct), ct));
    }

    public async Task<Result<bool>> ExcluirAsync(int id, CancellationToken ct = default)
    {
        var t = await _context.TiposComissao.FirstOrDefaultAsync(x => x.IdTipoComissao == id, ct);
        if (t == null)
            return Result<bool>.Fail(new ValidationError("IdTipoComissao", $"Tipo de comissão com ID {id} não encontrado."));

        // TC-D7: as regras do próprio tipo não contam como uso.
        if (await _referencias.EmUsoAsync(Tabela, id, [TabelaRegras], ct))
            return Result<bool>.Fail(new ValidationError("IdTipoComissao", MsgEmUso));

        // TC-D6 (ListPersist): as regras e depois o tipo, numa transação.
        await using var transacao = _context.Database.CurrentTransaction != null ? null : await _context.Database.BeginTransactionAsync(ct);
        _context.TiposComissaoRegra.RemoveRange(await _context.TiposComissaoRegra.Where(r => r.IdTipoComissao == id).ToListAsync(ct));
        await _context.SaveChangesAsync(ct);
        _context.TiposComissao.Remove(t);
        await _context.SaveChangesAsync(ct);
        if (transacao != null) await transacao.CommitAsync(ct);
        return Result<bool>.Ok(true);
    }

    /// <summary>TR-03 (RetornarValorBinario): valores do enum RegraComissao das marcas de filtro ligadas.</summary>
    public static int ValorBinario(TipoComissaoRegraDto r)
    {
        var total = 0;
        if (r.UsaComissionado) total += 2;
        if (r.UsaEstoque) total += 4;
        if (r.UsaTabelaPreco) total += 8;
        if (r.UsaGrupo) total += 16;
        if (r.UsaEstado) total += 32;
        if (r.UsaQtde) total += 64;
        if (r.UsaValor) total += 128;
        if (r.UsaCondicaoPagamento) total += 256;
        if (r.UsaAreaVenda) total += 512;
        if (r.UsaTipoComissao) total += 1024;
        if (r.UsaDesconto) total += 2048;
        if (r.UsaAcrescimo) total += 4096;
        if (r.UsaLinha) total += 8192;
        if (r.UsaFabricante) total += 16384;
        return total;
    }

    /// <summary>TR-02 (ValidarFiltroRegraComissao): algum filtro marcado.</summary>
    public static bool TemFiltro(TipoComissaoRegraDto r) => ValorBinario(r) > 0;

    private static List<ValidationError> Validar(SalvarTipoComissaoDto dto)
    {
        var erros = new List<ValidationError>();
        if (string.IsNullOrWhiteSpace(dto.Descricao))
            erros.Add(new ValidationError("Descricao", MsgDescricaoObrigatoria));

        var faixa = false;
        foreach (var (campo, valor) in new[] { ("PercentualVenda", dto.PercentualVenda),
                     ("PercentualRecebimento", dto.PercentualRecebimento), ("PercentualPedido", dto.PercentualPedido) })
            if (valor < 0 || valor > 100)
            {
                erros.Add(new ValidationError(campo, MsgValorForaFaixa));
                faixa = true;
            }
        if (!faixa && dto.PercentualVenda + dto.PercentualRecebimento + dto.PercentualPedido != 100m)
            erros.Add(new ValidationError("PercentualVenda", MsgSoma));

        if (dto.Regras != null && dto.Regras.Any(r => !TemFiltro(r)))
            erros.Add(new ValidationError("Regras", MsgFiltroRegra));
        return erros;
    }

    private static void Aplicar(TipoComissao t, SalvarTipoComissaoDto dto)
    {
        var d = dto.Descricao!.Trim();
        t.Descricao = d.Length > TamanhoDescricao ? d[..TamanhoDescricao] : d;
        t.Ativo = dto.Ativo;
        t.PercentualVenda = dto.PercentualVenda;
        t.PercentualRecebimento = dto.PercentualRecebimento;
        t.PercentualPedido = dto.PercentualPedido;
    }

    /// <summary>TC-D6: a lista que vem substitui a gravada; null não mexe.</summary>
    private async Task SincronizarRegrasAsync(int idTipo, List<TipoComissaoRegraDto>? regras, CancellationToken ct)
    {
        if (regras == null)
            return;
        var gravadas = await _context.TiposComissaoRegra.Where(r => r.IdTipoComissao == idTipo).ToListAsync(ct);
        var ficam = regras.Where(r => r.IdTipoComissaoRegra > 0).Select(r => r.IdTipoComissaoRegra).ToHashSet();
        _context.TiposComissaoRegra.RemoveRange(gravadas.Where(g => !ficam.Contains(g.IdTipoComissaoRegra)));

        foreach (var dto in regras)
        {
            var regra = gravadas.FirstOrDefault(g => dto.IdTipoComissaoRegra > 0 && g.IdTipoComissaoRegra == dto.IdTipoComissaoRegra);
            if (regra == null)
            {
                regra = new TipoComissaoRegra
                {
                    IdTipoComissaoRegra = await _gerador.ProximoAsync(SequencialRegra, SequencialTipo.Geral, ct),
                    IdTipoComissao = idTipo,
                };
                _context.TiposComissaoRegra.Add(regra);
            }
            AplicarRegra(regra, dto);
        }
    }

    private static void AplicarRegra(TipoComissaoRegra r, TipoComissaoRegraDto d)
    {
        r.Prioridade = d.Prioridade;
        r.UtilizaPercentualPadrao = d.UtilizaPercentualPadrao;
        r.AssumirPercentual = d.AssumirPercentual;
        r.SairRegraComissao = d.SairRegraComissao;
        r.UsaComissionado = d.UsaComissionado;
        r.UsaEstoque = d.UsaEstoque;
        r.UsaTabelaPreco = d.UsaTabelaPreco;
        r.UsaGrupo = d.UsaGrupo;
        r.UsaEstado = d.UsaEstado;
        r.UsaQtde = d.UsaQtde;
        r.UsaValor = d.UsaValor;
        r.UsaCondicaoPagamento = d.UsaCondicaoPagamento;
        r.UsaAreaVenda = d.UsaAreaVenda;
        r.UsaTipoComissao = d.UsaTipoComissao;
        r.UsaDesconto = d.UsaDesconto;
        r.UsaAcrescimo = d.UsaAcrescimo;
        r.UsaLinha = d.UsaLinha;
        r.UsaFabricante = d.UsaFabricante;
        r.UsaEquipe = false; // TC-D5
        r.ValorBinario = ValorBinario(d); // TR-03
    }

    private async Task<int?> CalculoComissaoAsync(CancellationToken ct)
    {
        var valor = await _parametros.GetParametroValorAsync(ParCalculoComissao, _contexto.IdEmpresa, _contexto.IdFilial, ct);
        return int.TryParse(valor, out var v) && v > 0 ? v : null;
    }

    /// <summary>TC-08: vazio ou Simples avisa; Intermediário e Avançado não.</summary>
    private async Task<string?> AvisoAsync(CancellationToken ct)
    {
        var calculo = await CalculoComissaoAsync(ct);
        return calculo is null or CalculoSimples ? AvisoCalculo : null;
    }

    private async Task<TipoComissaoResponseDto> ParaDtoCompletoAsync(TipoComissao t, string? aviso, CancellationToken ct)
    {
        var regras = await _read.TiposComissaoRegra.AsNoTracking().Where(r => r.IdTipoComissao == t.IdTipoComissao)
            .OrderBy(r => r.Prioridade).ThenBy(r => r.IdTipoComissaoRegra).ToListAsync(ct);
        var dto = ParaDto(t, await UsuarioAsync(t.IdUsuarioInclusao, ct), await UsuarioAsync(t.IdUsuarioAlteracao, ct),
            regras.Select(ParaDto).ToList());
        return dto with { Aviso = aviso };
    }

    private static TipoComissaoResponseDto ParaDto(TipoComissao t, string? usuarioInclusao, string? usuarioAlteracao,
        List<TipoComissaoRegraDto> regras) => new()
    {
        IdTipoComissao = t.IdTipoComissao,
        Descricao = t.Descricao,
        Ativo = t.Ativo,
        PercentualVenda = t.PercentualVenda ?? 0m,
        PercentualRecebimento = t.PercentualRecebimento ?? 0m,
        PercentualPedido = t.PercentualPedido ?? 0m,
        UsuarioInclusao = usuarioInclusao,
        DataInclusao = t.DataInclusao,
        HoraInclusao = t.HoraInclusao,
        UsuarioAlteracao = usuarioAlteracao,
        DataAlteracao = t.DataAlteracao,
        HoraAlteracao = t.HoraAlteracao,
        Regras = regras,
    };

    private static TipoComissaoRegraDto ParaDto(TipoComissaoRegra r) => new()
    {
        IdTipoComissaoRegra = r.IdTipoComissaoRegra,
        Prioridade = r.Prioridade,
        ValorBinario = r.ValorBinario,
        UtilizaPercentualPadrao = r.UtilizaPercentualPadrao,
        AssumirPercentual = r.AssumirPercentual,
        SairRegraComissao = r.SairRegraComissao,
        UsaComissionado = r.UsaComissionado,
        UsaEstoque = r.UsaEstoque,
        UsaTabelaPreco = r.UsaTabelaPreco,
        UsaGrupo = r.UsaGrupo,
        UsaEstado = r.UsaEstado,
        UsaQtde = r.UsaQtde,
        UsaValor = r.UsaValor,
        UsaCondicaoPagamento = r.UsaCondicaoPagamento,
        UsaAreaVenda = r.UsaAreaVenda,
        UsaTipoComissao = r.UsaTipoComissao,
        UsaDesconto = r.UsaDesconto ?? false,
        UsaAcrescimo = r.UsaAcrescimo ?? false,
        UsaLinha = r.UsaLinha,
        UsaFabricante = r.UsaFabricante,
    };

    private async Task<string?> UsuarioAsync(int? id, CancellationToken ct)
    {
        if (id is not int i)
            return null;
        // Projeção só de id e nome (RV-25: o banco atual não tem GLOUSUARIO.TemaModo).
        var nome = await _read.Usuarios.AsNoTracking().Where(u => u.IdUsuario == i).Select(u => u.Nome).FirstOrDefaultAsync(ct);
        return nome == null ? i.ToString() : $"{i} - {nome}";
    }
}
