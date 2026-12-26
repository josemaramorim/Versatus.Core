using Versatus.GestaoFinanceira.Domain.Bases;
using Versatus.SharedKernel.Enums;

namespace Versatus.GestaoFinanceira.Domain.ItensFinanceiros;

// Origem: servidor/objeto de negócio/gestao.financeira/ItemFinanceiro.cs (legado, `: ItemFinanceiroBase`)
// Tabela: FINITEMFINANCEIRO (21 colunas) — PK IDFINITEMFINANCEIRO, cadastro GLOBAL (sem filial).
// Mapa coluna→propriedade: specs/modulos/MOD-05/analysis/E5-item-rateio.md §2.1.
//
// POCO SÓ DE DADOS (Artigo III). Validações VAL-E5-51..54 e a persistência OP-E5-25..27 vivem no
// serviço do item (E5-T04). Da base: Valor é decimal, mas a coluna aceita NULL — NULL é lido como 0
// (decisão do usuário, 2026-12-26), que é o que o legado faz com o double. Ver ValorColuna.
public class ItemFinanceiro : ItemFinanceiroBase
{
    public string Descricao { get; set; } = string.Empty;
    public NaturezaTipo IdNatureza { get; set; }
    public int? IdOperacao { get; set; }
    public bool Padrao { get; set; }
    public bool Ativo { get; set; } = true;
    public bool Composto { get; set; }
    public bool ConsideraDiasCalculo { get; set; }

    // FINITEMFINANCEIRO.VALOR aceita NULL; o EF lê e grava a coluna por aqui (ItemFinanceiroMapping).
    // NULL vira 0 em Valor; na gravação vai sempre o Valor. Um conversor de valor não serve: o EF não
    // entrega o NULL do banco ao conversor de uma propriedade decimal (falha "Data is Null").
    private decimal? ValorColuna
    {
        get => Valor;
        set => Valor = value ?? 0m;
    }

    // Agregado: operações em que o item vale, por filial (FINITEMFINANCEIROOPERACAO) — Artigo V.
    private readonly List<ItemFinanceiroOperacao> _operacoes = [];
    public IReadOnlyList<ItemFinanceiroOperacao> Operacoes => _operacoes.AsReadOnly();

    // Auditoria
    public int? IdUsuarioInclusao { get; set; }
    public DateTime? DataInclusao { get; set; }
    public DateTime? HoraInclusao { get; set; }
    public int? IdUsuarioAlteracao { get; set; }
    public DateTime? DataAlteracao { get; set; }
    public DateTime? HoraAlteracao { get; set; }

    public void AdicionarOperacao(ItemFinanceiroOperacao operacao)
    {
        ArgumentNullException.ThrowIfNull(operacao);
        _operacoes.Add(operacao);
    }

    public bool RemoverOperacao(ItemFinanceiroOperacao operacao) => _operacoes.Remove(operacao);
}
