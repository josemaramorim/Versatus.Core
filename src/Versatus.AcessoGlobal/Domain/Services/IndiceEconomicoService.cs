using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Versatus.AcessoGlobal.Domain.DTOs;
using Versatus.AcessoGlobal.Domain.Entities;
using Versatus.AcessoGlobal.Domain.Repositories;
using Versatus.AcessoGlobal.Infrastructure;
using Versatus.Framework.Pagination;
using Versatus.Framework.Sequences;
using Versatus.Framework.Validation;

namespace Versatus.AcessoGlobal.Domain.Services;

// Origem: acesso.global/IndiceEconomico.cs (construtor:45-51, ValidarTipoCorrecao:120-135, setter IdTipoCorrecao:272-288,
// GetLangBaseItems:428-432) + cliente/aplicativo.acesso.global/FIndiceEconomico.cs (FBaseCadastro).
// Spec: docs/spec_findiceeconomico.md v1.0 — VAL-IE-01..05, OP-IE-01..03, IE-D1 (E5-T09b0c0).
public class IndiceEconomicoService : IIndiceEconomicoService
{
    public const int PaiTipoIndice = 102;
    public const int PaiTipoCorrecao = 108;
    public const int PaiModoCorrecao = 105;

    public const string Tabela = "GLOINDICEECONOMICO";
    public const string TabelaValores = "GLOINDICEECONOMICOVALOR";

    /// <summary>ControleErro.cs:283-284 (PropriedadeObrigatoria), com o rótulo do campo.</summary>
    public const string MsgDescricaoObrigatoria = "O campo Descrição é obrigatório";
    public const string MsgDescricaoTamanho = "A descrição deve ter no máximo 50 caracteres.";
    public const string MsgSiglaObrigatoria = "O campo Sigla é obrigatório";
    public const string MsgSiglaTamanho = "A sigla deve ter no máximo 10 caracteres.";

    /// <summary>VAL-IE-03 — nova: no legado o spin (0 a 5) impedia.</summary>
    public const string MsgDecimais = "Decimais deve estar entre 0 e 5.";

    /// <summary>VAL-IE-04 (Regra 19) — novas: no legado os combos impediam.</summary>
    public const string MsgTipoIndiceInvalido = "Tipo de índice inválido.";
    public const string MsgTipoCorrecaoInvalido = "Tipo de correção inválido.";
    public const string MsgModoCorrecaoInvalido = "Opção de dias não úteis inválida.";

    /// <summary>
    /// VAL-IE-05 — ValorInvalidoException(ValorInvalido, GetItemText(this, 1)): o prefixo "Valor inválido.\r\n"
    /// (ExceptionLanguage 6) + o texto do item 1 (IndiceEconomico.cs:430).
    /// </summary>
    public const string MsgTipoCorrecaoComValores =
        "Valor inválido.\r\nPara alterar o tipo de correção deve ser excluído os lançamentos de valor para este índice econômico.";

    /// <summary>IE-D1 — nova: no legado a FK recusava com erro de banco.</summary>
    public const string MsgEmUso = "Este índice econômico está sendo usado e não pode ser excluído.";

    private const string SequencialNome = "IndiceEconomico";

    private readonly AcessoGlobalDbContext _context;
    private readonly AcessoGlobalReadDbContext _read;
    private readonly IGeradorSequencial _geradorSequencial;
    private readonly IIndiceEconomicoValores _valores;
    private readonly ITabelaReferencias _referencias;

    public IndiceEconomicoService(
        AcessoGlobalDbContext context,
        AcessoGlobalReadDbContext read,
        IGeradorSequencial geradorSequencial,
        IIndiceEconomicoValores valores,
        ITabelaReferencias referencias)
    {
        _context = context;
        _read = read;
        _geradorSequencial = geradorSequencial;
        _valores = valores;
        _referencias = referencias;
    }

    public async Task<PagedResult<IndiceEconomicoResponseDto>> ListarPaginadoAsync(int page, int limit, string? search,
        bool? ativo, CancellationToken cancellationToken = default)
    {
        var query = _read.IndicesEconomicos.AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(search))
            query = query.Where(i => i.Descricao.Contains(search) || i.Sigla.Contains(search));
        if (ativo.HasValue)
            query = query.Where(i => i.Ativo == ativo.Value);

        // SQL Server 2008: materializa antes de paginar.
        var todos = await query.OrderBy(i => i.Descricao).ToListAsync(cancellationToken);
        var nomes = await NomesAsync(cancellationToken);

        if (page < 1) page = 1;
        if (limit < 1) limit = 10;
        // A lista não mostra a trava do tipo de correção (só o detalhe a usa): sem consulta por linha.
        var pagina = todos.Skip((page - 1) * limit).Take(limit).Select(i => ParaDto(i, false, nomes)).ToList();

        return new PagedResult<IndiceEconomicoResponseDto>(pagina, todos.Count);
    }

    public async Task<IndiceEconomicoResponseDto?> ObterPorIdAsync(int id, CancellationToken cancellationToken = default)
    {
        var i = await _read.IndicesEconomicos.AsNoTracking().FirstOrDefaultAsync(x => x.IdIndiceEconomico == id, cancellationToken);
        return i == null ? null : await ParaDtoAsync(i, cancellationToken);
    }

    public async Task<IReadOnlyList<IndiceEconomicoLookupDto>> LookupAsync(string? texto, CancellationToken cancellationToken = default)
    {
        var query = _read.IndicesEconomicos.AsNoTracking().Where(i => i.Ativo);

        if (!string.IsNullOrWhiteSpace(texto))
        {
            var termo = texto.Trim();
            query = int.TryParse(termo, out var id)
                ? query.Where(i => i.IdIndiceEconomico == id || i.Descricao.Contains(termo) || i.Sigla.Contains(termo))
                : query.Where(i => i.Descricao.Contains(termo) || i.Sigla.Contains(termo));
        }

        var lista = await query.OrderBy(i => i.Descricao).ToListAsync(cancellationToken);
        return lista.Select(i => new IndiceEconomicoLookupDto(i.IdIndiceEconomico, i.Descricao, i.Sigla)).ToList();
    }

    /// <summary>Os filhos de 102, 108 e 105 pela ORDEM do banco (Regra 19); o 0 não entra como opção.</summary>
    public async Task<IndiceEconomicoEnumeradosDto> ListarEnumeradosAsync(CancellationToken cancellationToken = default)
    {
        var linhas = await _read.TiposEnumerados.AsNoTracking()
            .Where(t => t.IdTipoEnumeradoPai == PaiTipoIndice || t.IdTipoEnumeradoPai == PaiTipoCorrecao
                || t.IdTipoEnumeradoPai == PaiModoCorrecao)
            .ToListAsync(cancellationToken);

        List<OpcaoEnumeradoDto> Do(int pai) => linhas.Where(t => t.IdTipoEnumeradoPai == pai).OrderBy(t => t.Ordem)
            .Select(t => new OpcaoEnumeradoDto(t.IdTipoEnumerado, t.Descricao)).ToList();

        return new IndiceEconomicoEnumeradosDto(Do(PaiTipoIndice), Do(PaiTipoCorrecao), Do(PaiModoCorrecao));
    }

    public async Task<Result<IndiceEconomicoResponseDto>> CriarAsync(SalvarIndiceEconomicoDto dto,
        CancellationToken cancellationToken = default)
    {
        var erros = await ValidarAsync(dto, cancellationToken);
        if (erros.Count > 0)
            return Result<IndiceEconomicoResponseDto>.Fail(erros.ToArray());

        var i = new IndiceEconomico
        {
            IdIndiceEconomico = await _geradorSequencial.ProximoAsync(SequencialNome, SequencialTipo.Geral, cancellationToken),
        };
        Aplicar(i, dto);

        _context.IndicesEconomicos.Add(i);
        await _context.SaveChangesAsync(cancellationToken);

        return Result<IndiceEconomicoResponseDto>.Ok(ParaDto(i, false, await NomesAsync(cancellationToken)));
    }

    public async Task<Result<IndiceEconomicoResponseDto>> AtualizarAsync(int id, SalvarIndiceEconomicoDto dto,
        CancellationToken cancellationToken = default)
    {
        var i = await _context.IndicesEconomicos.FirstOrDefaultAsync(x => x.IdIndiceEconomico == id, cancellationToken);
        if (i == null)
            return Result<IndiceEconomicoResponseDto>.Fail(
                new ValidationError("IdIndiceEconomico", $"Índice econômico com ID {id} não encontrado."));

        var erros = await ValidarAsync(dto, cancellationToken);
        // VAL-IE-05: o setter IdTipoCorrecao só confere quando o valor muda
        if (erros.Count == 0 && (i.IdTipoCorrecao ?? 0) != (dto.IdTipoCorrecao ?? 0)
            && await _valores.ExistemAsync(id, cancellationToken))
            erros.Add(new ValidationError("IdTipoCorrecao", MsgTipoCorrecaoComValores));
        if (erros.Count > 0)
            return Result<IndiceEconomicoResponseDto>.Fail(erros.ToArray());

        // OP-IE-02: moeda singular/plural (sem campo na tela) ficam como estão
        Aplicar(i, dto);
        await _context.SaveChangesAsync(cancellationToken);

        return Result<IndiceEconomicoResponseDto>.Ok(await ParaDtoAsync(i, cancellationToken));
    }

    public async Task<Result<bool>> ExcluirAsync(int id, CancellationToken cancellationToken = default)
    {
        var i = await _context.IndicesEconomicos.FirstOrDefaultAsync(x => x.IdIndiceEconomico == id, cancellationToken);
        if (i == null)
            return Result<bool>.Fail(new ValidationError("IdIndiceEconomico", $"Índice econômico com ID {id} não encontrado."));

        // IE-D1: os valores do próprio índice não contam como uso
        if (await _referencias.EmUsoAsync(Tabela, id, [TabelaValores], cancellationToken))
            return Result<bool>.Fail(new ValidationError("IdIndiceEconomico", MsgEmUso));

        // OP-IE-03 (ObjectMaster.ExecutarExcluir): os valores e depois o índice, numa transação
        await using var transacao = _context.Database.CurrentTransaction != null
            ? null
            : await _context.Database.BeginTransactionAsync(cancellationToken);
        await _valores.RemoverAsync(id, cancellationToken);
        _context.IndicesEconomicos.Remove(i);
        await _context.SaveChangesAsync(cancellationToken);
        if (transacao != null) await transacao.CommitAsync(cancellationToken);
        return Result<bool>.Ok(true);
    }

    private static void Aplicar(IndiceEconomico i, SalvarIndiceEconomicoDto dto)
    {
        i.Descricao = dto.Descricao;
        i.Sigla = dto.Sigla;
        i.Ativo = dto.Ativo;
        i.IdTipoIndice = dto.IdTipoIndice;
        i.IdTipoCorrecao = dto.IdTipoCorrecao;
        i.IdModoCorrecao = dto.IdModoCorrecao;
        i.CasasDecimais = dto.CasasDecimais;
    }

    private async Task<List<ValidationError>> ValidarAsync(SalvarIndiceEconomicoDto dto, CancellationToken cancellationToken)
    {
        var erros = new List<ValidationError>();

        // VAL-IE-01 / 02
        if (string.IsNullOrWhiteSpace(dto.Descricao))
            erros.Add(new ValidationError("Descricao", MsgDescricaoObrigatoria));
        else if (dto.Descricao.Length > 50)
            erros.Add(new ValidationError("Descricao", MsgDescricaoTamanho));

        if (string.IsNullOrWhiteSpace(dto.Sigla))
            erros.Add(new ValidationError("Sigla", MsgSiglaObrigatoria));
        else if (dto.Sigla.Length > 10)
            erros.Add(new ValidationError("Sigla", MsgSiglaTamanho));

        // VAL-IE-03
        if (dto.CasasDecimais is < 0 or > 5)
            erros.Add(new ValidationError("CasasDecimais", MsgDecimais));

        // VAL-IE-04 (Regra 19): 0 e nulo = "não informado"
        await ConferirAsync(erros, dto.IdTipoIndice, PaiTipoIndice, "IdTipoIndice", MsgTipoIndiceInvalido, cancellationToken);
        await ConferirAsync(erros, dto.IdTipoCorrecao, PaiTipoCorrecao, "IdTipoCorrecao", MsgTipoCorrecaoInvalido, cancellationToken);
        await ConferirAsync(erros, dto.IdModoCorrecao, PaiModoCorrecao, "IdModoCorrecao", MsgModoCorrecaoInvalido, cancellationToken);

        return erros;
    }

    private async Task ConferirAsync(List<ValidationError> erros, int? codigo, int pai, string campo, string mensagem,
        CancellationToken cancellationToken)
    {
        if (codigo is null or 0)
            return;
        var existe = await _read.TiposEnumerados.AsNoTracking()
            .AnyAsync(t => t.IdTipoEnumerado == codigo && t.IdTipoEnumeradoPai == pai, cancellationToken);
        if (!existe)
            erros.Add(new ValidationError(campo, mensagem));
    }

    private async Task<Dictionary<int, string>> NomesAsync(CancellationToken cancellationToken)
    {
        var linhas = await _read.TiposEnumerados.AsNoTracking()
            .Where(t => t.IdTipoEnumeradoPai == PaiTipoIndice || t.IdTipoEnumeradoPai == PaiTipoCorrecao
                || t.IdTipoEnumeradoPai == PaiModoCorrecao || t.IdTipoEnumerado == 0)
            .Select(t => new { t.IdTipoEnumerado, t.Descricao })
            .ToListAsync(cancellationToken);
        return linhas.GroupBy(t => t.IdTipoEnumerado).ToDictionary(g => g.Key, g => g.First().Descricao);
    }

    private async Task<IndiceEconomicoResponseDto> ParaDtoAsync(IndiceEconomico i, CancellationToken cancellationToken) =>
        ParaDto(i, await _valores.ExistemAsync(i.IdIndiceEconomico, cancellationToken), await NomesAsync(cancellationToken));

    private static IndiceEconomicoResponseDto ParaDto(IndiceEconomico i, bool possuiValores, IReadOnlyDictionary<int, string> nomes)
    {
        string? Nome(int? id) => id is { } v && nomes.TryGetValue(v, out var n) ? n : null;
        return new(i.IdIndiceEconomico, i.Descricao, i.Sigla, i.Ativo, i.IdTipoIndice, Nome(i.IdTipoIndice), i.IdTipoCorrecao,
            Nome(i.IdTipoCorrecao), i.IdModoCorrecao, Nome(i.IdModoCorrecao), i.CasasDecimais, i.MoedaSingular, i.MoedaPlural,
            possuiValores);
    }
}
