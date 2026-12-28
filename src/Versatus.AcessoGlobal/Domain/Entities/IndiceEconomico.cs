namespace Versatus.AcessoGlobal.Domain.Entities;

/// <summary>
/// Índice econômico (moeda ou indicador) da conversão de valores (E5-T09b0c0, MOD-02).
/// Origem: servidor/objeto de negócio/acesso.global/IndiceEconomico.cs (legado).
/// Tabela: GloIndiceEconomico. Spec: docs/spec_findiceeconomico.md. Sem auditoria (a tabela não tem as colunas).
/// DIASUTEIS fica fora: o objeto do legado não usa a coluna.
/// </summary>
public class IndiceEconomico
{
    /// <summary>IDGLOINDICEECONOMICO — sequencial "IndiceEconomico" (AutoSequencial do legado).</summary>
    public int IdIndiceEconomico { get; set; }

    public string Descricao { get; set; } = string.Empty;

    public string Sigla { get; set; } = string.Empty;

    /// <summary>Construtor do legado: novo = ativo.</summary>
    public bool Ativo { get; set; } = true;

    // Regra 19: int? e não enum — o banco usa o 0 ("Não informado"), que os enums do legado não têm.

    /// <summary>IDTIPOINDICE — GLOTIPOENUMERADO pai 102. Construtor do legado: Moeda (104).</summary>
    public int? IdTipoIndice { get; set; } = 104;

    /// <summary>IDTIPOCORRECAO — pai 108. Construtor do legado: Diário (109).</summary>
    public int? IdTipoCorrecao { get; set; } = 109;

    /// <summary>IDMODOCORRECAO — pai 105 ("Em dias não úteis"). Construtor do legado: UsarDataAnterior (106).</summary>
    public int? IdModoCorrecao { get; set; } = 106;

    public int CasasDecimais { get; set; }

    /// <summary>Mapeadas pelo legado, sem campo na tela: preservadas na alteração (OP-IE-02).</summary>
    public string? MoedaSingular { get; set; }

    public string? MoedaPlural { get; set; }
}
