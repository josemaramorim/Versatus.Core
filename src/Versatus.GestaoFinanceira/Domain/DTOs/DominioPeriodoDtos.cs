namespace Versatus.GestaoFinanceira.Domain.DTOs;

// Contrato: specs/modulos/MOD-05/contracts/dominio-periodo.md (E2-T06). Requests das operações de
// período (handlers do E2-T05 — Application/Handlers/Periodo) e respostas das consultas. Enums trafegam
// pelo valor inteiro gravado no banco (FormaPagtoTipo = 122, 123…), como nos DTOs do E3.

/// <summary>Abertura de período (OP-E2-03 — FDominioFinanceiroAbertura).</summary>
/// <param name="IdUsuarioCaixa">Usuário do caixa a abrir.</param>
/// <param name="IdUsuarioSangria">Usuário de quem sai o dinheiro da abertura.</param>
/// <param name="Valor">Dinheiro da abertura (0 = abre sem dinheiro).</param>
public sealed record AbrirPeriodoDto(int IdUsuarioCaixa, int IdUsuarioSangria, decimal Valor);

/// <summary>Quantidade e valor informados para uma forma na conferência do fechamento.</summary>
/// <param name="TipoFormaPagto">Valor de <c>FormaPagtoTipo</c> (ex.: 122 = Dinheiro).</param>
public sealed record FormaInformadaDto(int TipoFormaPagto, int Quantidade, decimal ValorInformado);

/// <summary>Fechamento de período (OP-E2-04/05 — FDominioFinanceiroFechamento).</summary>
/// <param name="IdUsuarioCaixa">Usuário do caixa a fechar.</param>
/// <param name="IdUsuarioSuprimento">Usuário que recebe o valor do fechamento.</param>
/// <param name="Formas">Valores informados por forma (formas sem linha = nada informado).</param>
public sealed record FecharPeriodoDto(int IdUsuarioCaixa, int IdUsuarioSuprimento, IReadOnlyList<FormaInformadaDto>? Formas);

/// <summary>Suprimento de dinheiro (OP-E2-08 — FSuprimentoDinheiro). A origem é o usuário logado.</summary>
public sealed record SuprimentoDinheiroDto(int IdUsuarioSuprimento, decimal Valor);

/// <summary>
/// Abertura do domínio padrão (OP-E2-06 — FDominioPadraoAbertura). Com <paramref name="IdDominio"/>, abre um
/// domínio existente; sem, cria um com <paramref name="Descricao"/>. <paramref name="IdsPerfis"/> nulo = o
/// único perfil do usuário principal (como a tela marca sozinha).
/// </summary>
public sealed record AbrirDominioPadraoDto(int? IdDominio, string? Descricao, int IdCaixaBanco,
    IReadOnlyList<DominioUsuarioItemDto>? Usuarios, IReadOnlyList<int>? IdsPerfis);

/// <summary>
/// Resultado de abrir/fechar período e abrir/fechar o domínio padrão: o período aberto ou fechado.
/// <c>0</c> no fechamento do padrão = o legado saiu sem gravar e sem erro (padrão sem período aberto).
/// </summary>
public sealed record OperacaoPeriodoDto(int IdDominioPeriodo);

/// <summary>
/// Resultado do suprimento: o lançamento gravado. <c>0</c> = o legado saiu sem gravar e sem erro (o usuário
/// logado não tem período atual).
/// </summary>
public sealed record LanctoPeriodoDto(int IdDominioPeriodoLacto);

/// <summary>Situação do período do usuário (PeriodosAbertos.PeriodoAberto).</summary>
public sealed record PeriodoStatusDto(Versatus.SharedKernel.Enums.PeriodoStatus Status);

/// <summary>Período aberto do usuário logado; <c>null</c> quando não se aplica ou não está aberto (VAL-E2-42).</summary>
public sealed record PeriodoAtualDto(int? IdDominioPeriodo);

/// <summary>Usuário principal do domínio padrão (VAL-E2-28).</summary>
public sealed record UsuarioPadraoDto(int? IdUsuario);

/// <summary>Valor do lançamento de abertura do período (DominioPeriodo.RetornarValorAbertura).</summary>
public sealed record ValorAberturaDto(decimal Valor);

/// <summary>Permissão de trocar o caixa/banco do movimento (OP-E2-14).</summary>
public sealed record PodeEditarCaixaBancoDto(bool Pode);

/// <summary>
/// Linha da conferência do fechamento por forma (ResumoDominioPeriodoFormaPagtoConsulta). Totais e diferença
/// sem arredondamento extra (Q1); <c>ValorCalculado</c> do cheque emitido = quantidade de folhas (Q8).
/// </summary>
public sealed record FormaFechamentoDto(
    int IdDominioPeriodo,
    int TipoFormaPagto,
    string Descricao,
    decimal? Credito,
    decimal? Debito,
    decimal Saldo,
    decimal ValorCalculado,
    int Quantidade,
    decimal ValorInformado,
    decimal ValorConferencia,
    decimal Diferenca);

/// <summary>Conferência do fechamento do período (OP-E2-15): formas, divergentes e totais.</summary>
public sealed record FechamentoPeriodoDto(
    IReadOnlyList<FormaFechamentoDto> Formas,
    IReadOnlyList<FormaFechamentoDto> Divergentes,
    decimal TotalCalculado,
    decimal TotalConferencia);
