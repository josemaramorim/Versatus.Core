using Versatus.AcessoGlobal.Domain.Repositories;
using Versatus.Framework.Context;
using Versatus.Framework.Pagination;
using Versatus.Framework.Sequences;
using Versatus.Framework.Validation;
using Versatus.GestaoFinanceira.Domain.DTOs;
using Versatus.GestaoFinanceira.Domain.ItensFinanceiros;
using Versatus.GestaoFinanceira.Domain.Repositories;

namespace Versatus.GestaoFinanceira.Domain.Services;

/// <summary>
/// Cadastro do item financeiro (E5-T04a). Origem (legado): <c>ItemFinanceiro.cs</c>
/// (<c>[AutoSequencial("IdItemFinanceiro")]</c> — sequencial geral, <c>OnBeforeExecutarPersistir</c> 118-134) e
/// <c>ItemFinanceiroOperacao.cs</c> (+ lista). Matriz: OP-E5-25 (inclusão/alteração), OP-E5-26 (exclusão),
/// OP-E5-27 (operações do item); VAL-E5-51..57 em <see cref="ItemFinanceiroValidador"/>.
/// </summary>
public class ItemFinanceiroService(
    IItemFinanceiroRepository repository,
    IItemFinanceiroConsulta consulta,
    IParametroRepository parametroRepository,
    IGeradorSequencial geradorSequencial,
    IContextoExecucao contexto) : IItemFinanceiroService
{
    public const string NomeSequencial = "ItemFinanceiro";
    public const string ParametroUsaClasse = "UsaClasse";
    public const string MsgNaoEncontrado = "Item financeiro não encontrado.";

    /// <summary>ValidacaoSinteticoAnalitico (sal, 1) com <c>{0}</c> = "Classe" (RetornarDescricaoBusca de IClasse).</summary>
    public const string MsgClasseSintetica = "Classe deve ser do tipo 'analítico'.";

    /// <summary>Sem texto no legado (Factory.Retornar falha e o setter descarta a classe) — mensagem nova.</summary>
    public const string MsgClasseNaoEncontrada = "Classe não encontrada.";

    /// <summary>Sem texto no legado (a FK recusa pelo banco, OP-E5-26) — mensagem nova, como no E4-T07b.</summary>
    public const string MsgItemEmUso = "Este item financeiro já foi utilizado e não pode ser excluído.";

    /// <summary>Projeto.Geral.Enumerado.SinteticoAnalitico.Sintetico (tipoenumerado.cs) — FINCLASSE.IDTIPO.</summary>
    public const int IdSintetico = 33;

    public async Task<PagedResult<ItemFinanceiroListaDto>> ListarPaginadoAsync(FiltroItemFinanceiroDto filtro,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(filtro);

        // Artigo VII.5 — materializa antes de paginar (SQL Server 2008).
        var todos = await repository.ListarAsync(filtro.Texto, filtro.Ativo, cancellationToken);
        var pagina = Math.Max(filtro.Page, 1);
        var tamanho = Math.Max(filtro.Limit, 1);

        return new PagedResult<ItemFinanceiroListaDto>(
            [.. todos.Skip((pagina - 1) * tamanho).Take(tamanho).Select(ParaListaDto)], todos.Count);
    }

    public async Task<ItemFinanceiroDto?> ObterPorIdAsync(int idItemFinanceiro, CancellationToken cancellationToken = default)
        => await repository.ObterAsync(idItemFinanceiro, cancellationToken) is { } item ? ParaDto(item) : null;

    public async Task<Result<ItemFinanceiroDto>> CriarAsync(SalvarItemFinanceiroDto dto, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(dto);

        var item = new ItemFinanceiro();
        Copiar(dto, item);
        var linhas = Linhas(dto);

        var validacao = await ValidarAsync(item, linhas, cancellationToken);
        if (!validacao.IsValid)
            return Result<ItemFinanceiroDto>.Fail([.. validacao.Errors]);

        await using var transacao = await repository.IniciarTransacaoAsync(cancellationToken);

        item.IdItemFinanceiro = await geradorSequencial.ProximoAsync(NomeSequencial, SequencialTipo.Geral, cancellationToken);
        item.IdUsuarioInclusao = contexto.IdUsuario;
        item.DataInclusao = DateTime.Today;
        item.HoraInclusao = DateTime.Now;

        foreach (var linha in linhas)
            item.AdicionarOperacao(NovaOperacao(item.IdItemFinanceiro, linha));

        await repository.AddAsync(item, cancellationToken);
        await repository.SaveChangesAsync(cancellationToken);
        await transacao.CommitAsync(cancellationToken);

        return Result<ItemFinanceiroDto>.Ok(ParaDto(item));
    }

    public async Task<Result<ItemFinanceiroDto>> AtualizarAsync(int idItemFinanceiro, SalvarItemFinanceiroDto dto,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(dto);

        var existente = await repository.ObterParaEdicaoAsync(idItemFinanceiro, cancellationToken);
        if (existente is null)
            return Result<ItemFinanceiroDto>.Fail(new ValidationError(nameof(ItemFinanceiro.IdItemFinanceiro), MsgNaoEncontrado));

        // Valida numa cópia: com erro, nada muda no item rastreado.
        var proposto = new ItemFinanceiro { IdItemFinanceiro = idItemFinanceiro };
        Copiar(dto, proposto);
        var linhas = Linhas(dto);

        var validacao = await ValidarAsync(proposto, linhas, cancellationToken);
        if (!validacao.IsValid)
            return Result<ItemFinanceiroDto>.Fail([.. validacao.Errors]);

        await using var transacao = await repository.IniciarTransacaoAsync(cancellationToken);

        Copiar(dto, existente);
        ItemFinanceiroValidador.AplicarRegrasDosSetters(existente);
        existente.IdUsuarioAlteracao = contexto.IdUsuario;
        existente.DataAlteracao = DateTime.Today;
        existente.HoraAlteracao = DateTime.Now;

        SincronizarOperacoes(existente, linhas);

        await repository.SaveChangesAsync(cancellationToken);
        await transacao.CommitAsync(cancellationToken);

        return Result<ItemFinanceiroDto>.Ok(ParaDto(existente));
    }

    public async Task<ValidationResult> ExcluirAsync(int idItemFinanceiro, CancellationToken cancellationToken = default)
    {
        var existente = await repository.ObterParaEdicaoAsync(idItemFinanceiro, cancellationToken);
        if (existente is null)
            return ValidationResult.Fail(new ValidationError(nameof(ItemFinanceiro.IdItemFinanceiro), MsgNaoEncontrado));

        if (await consulta.ItemEmUsoAsync(idItemFinanceiro, cancellationToken))
            return ValidationResult.Fail(new ValidationError(nameof(ItemFinanceiro.IdItemFinanceiro), MsgItemEmUso));

        await using var transacao = await repository.IniciarTransacaoAsync(cancellationToken);

        // OP-E5-26: apaga as operações do item e o item.
        foreach (var operacao in existente.Operacoes.ToList())
            existente.RemoverOperacao(operacao);

        await repository.DeleteAsync(existente, cancellationToken);
        await repository.SaveChangesAsync(cancellationToken);
        await transacao.CommitAsync(cancellationToken);

        return ValidationResult.Ok();
    }

    // ---- Validação (ordem do legado: setters → Validate do item → Validate das operações) --------------

    private async Task<ValidationResult> ValidarAsync(ItemFinanceiro item, List<LinhaOperacaoItem> linhas,
        CancellationToken cancellationToken)
    {
        ItemFinanceiroValidador.AplicarRegrasDosSetters(item);

        var faixa = ItemFinanceiroValidador.ValidarFaixa(item);
        if (!faixa.IsValid)
            return faixa;

        var operacoes = ItemFinanceiroValidador.ValidarOperacoes(linhas);
        if (!operacoes.IsValid)
            return operacoes;

        var classes = await ResolverClassesAsync(linhas, cancellationToken);
        if (!classes.IsValid)
            return classes;

        var rotuloCalculo = await RotuloAsync((int)item.IdCalculo, item.IdCalculo.ToString(), cancellationToken);
        var rotuloAplicacao = await RotuloAsync((int)item.IdAplicacao, item.IdAplicacao.ToString(), cancellationToken);
        var regras = ItemFinanceiroValidador.Validar(item, rotuloCalculo, rotuloAplicacao);
        if (!regras.IsValid)
            return regras;

        return ItemFinanceiroValidador.ValidarClasses(linhas, await UsaClasseAsync(cancellationToken));
    }

    /// <summary>
    /// Setter <c>IdClasse</c> → <c>ValidacaoSinteticoAnalitico.RetornarValorValido</c>: 0 vira nulo; classe sintética
    /// ou inexistente na filial da linha é recusada.
    /// </summary>
    private async Task<ValidationResult> ResolverClassesAsync(List<LinhaOperacaoItem> linhas, CancellationToken cancellationToken)
    {
        for (var i = 0; i < linhas.Count; i++)
        {
            var linha = linhas[i];
            if (linha.IdClasse is null or 0)
            {
                linhas[i] = linha with { IdClasse = null };
                continue;
            }

            var tipo = await consulta.ObterTipoClasseAsync(linha.IdClasse.Value, linha.IdFilial ?? contexto.IdFilial, cancellationToken);
            if (tipo is null)
                return ValidationResult.Fail(new ValidationError(nameof(LinhaOperacaoItem.IdClasse), MsgClasseNaoEncontrada));
            if (tipo == IdSintetico)
                return ValidationResult.Fail(new ValidationError(nameof(LinhaOperacaoItem.IdClasse), MsgClasseSintetica));
        }

        return ValidationResult.Ok();
    }

    private async Task<string> RotuloAsync(int idEnumerado, string padrao, CancellationToken cancellationToken)
        => await consulta.ObterRotuloEnumeradoAsync(idEnumerado, cancellationToken) ?? padrao;

    private async Task<bool> UsaClasseAsync(CancellationToken cancellationToken)
    {
        var valor = await parametroRepository.GetParametroValorAsync(ParametroUsaClasse, contexto.IdEmpresa, contexto.IdFilial, cancellationToken);
        return bool.TryParse(valor, out var ligado) && ligado;
    }

    // ---- Operações do item (OP-E5-27) -----------------------------------------------------------------

    private void SincronizarOperacoes(ItemFinanceiro item, List<LinhaOperacaoItem> linhas)
    {
        var pedidas = linhas.ToDictionary(l => (l.IdOperacao, IdFilial: l.IdFilial ?? contexto.IdFilial));

        foreach (var atual in item.Operacoes.ToList())
        {
            if (!pedidas.TryGetValue((atual.IdOperacao, atual.IdFilial), out var linha))
            {
                item.RemoverOperacao(atual);
                continue;
            }

            atual.IdClasse = linha.IdClasse;
            atual.IdHistoricoPadrao = linha.IdHistoricoPadrao;
            atual.IdUsuarioAlteracao = contexto.IdUsuario;
            atual.DataAlteracao = DateTime.Today;
            atual.HoraAlteracao = DateTime.Now;
            pedidas.Remove((atual.IdOperacao, atual.IdFilial));
        }

        foreach (var linha in pedidas.Values)
            item.AdicionarOperacao(NovaOperacao(item.IdItemFinanceiro, linha));
    }

    private ItemFinanceiroOperacao NovaOperacao(int idItemFinanceiro, LinhaOperacaoItem linha) => new()
    {
        IdItemFinanceiro = idItemFinanceiro,
        IdFilial = linha.IdFilial ?? contexto.IdFilial,
        IdOperacao = linha.IdOperacao,
        IdClasse = linha.IdClasse,
        IdHistoricoPadrao = linha.IdHistoricoPadrao,
        IdUsuarioInclusao = contexto.IdUsuario,
        DataInclusao = DateTime.Today,
        HoraInclusao = DateTime.Now,
    };

    // ---- Mapeamento ----------------------------------------------------------------------------------

    private static List<LinhaOperacaoItem> Linhas(SalvarItemFinanceiroDto dto)
        => [.. (dto.Operacoes ?? []).Select(o => new LinhaOperacaoItem(o.IdOperacao, o.IdFilial, o.IdClasse, o.IdHistoricoPadrao, o.IdOperacaoGravada))];

    private static void Copiar(SalvarItemFinanceiroDto dto, ItemFinanceiro item)
    {
        item.Descricao = dto.Descricao;
        item.IdNatureza = dto.IdNatureza;
        item.IdCalculo = dto.IdCalculo;
        item.IdAplicar = dto.IdAplicar;
        item.IdAplicacao = dto.IdAplicacao;
        item.Dias = dto.Dias;
        item.Valor = dto.Valor;
        item.AplicarComissao = dto.AplicarComissao;
        item.IdIndiceEconomico = dto.IdIndiceEconomico;
        item.IdOperacao = dto.IdOperacao;
        item.Padrao = dto.Padrao;
        item.Ativo = dto.Ativo;
        item.Composto = dto.Composto;
        item.ConsideraDiasCalculo = dto.ConsideraDiasCalculo;
    }

    private static ItemFinanceiroListaDto ParaListaDto(ItemFinanceiro item)
        => new(item.IdItemFinanceiro, item.Descricao, item.IdNatureza, item.IdCalculo, item.Valor, item.Padrao, item.Ativo);

    private static ItemFinanceiroDto ParaDto(ItemFinanceiro item)
        => new(item.IdItemFinanceiro, item.Descricao, item.IdNatureza, item.IdCalculo, item.IdAplicar, item.IdAplicacao, item.Dias,
            item.Valor, item.AplicarComissao, item.IdIndiceEconomico, item.IdOperacao, item.Padrao, item.Ativo, item.Composto,
            item.ConsideraDiasCalculo,
            [.. item.Operacoes.OrderBy(o => o.IdFilial).ThenBy(o => o.IdOperacao)
                .Select(o => new ItemFinanceiroOperacaoDto(o.IdOperacao, o.IdFilial, o.IdClasse, o.IdHistoricoPadrao))]);
}
