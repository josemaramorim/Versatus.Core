using Versatus.SharedKernel.Enums;

namespace Versatus.GestaoFinanceira.Domain.Movimentos.Formas;

// Origem: servidor/objeto de negócio/gestao.financeira/FormaMovInfoCartao.cs (legado). Dados do cartão (OP-E5-23).
public class FormaMovInfoCartao : FormaMovInfo
{
    private FormaPagtoTipo formaTipo;

    public int NumeroParcelas { get; set; }
    public string? NumeroAutorizacaoCartao { get; set; }
    public bool UsaIntegracaoEletronica { get; set; }
    public IndicadorParcelaCartaoCredito? IdIndicadorParcelaCartaoCredito { get; set; }

    /// <summary>IdBandeiraCartao (GLOBANDEIRACARTAO), opcional.</summary>
    public int? IdBandeiraCartao { get; set; }

    /// <summary>IdInstituicaoFinanceiraFiscal: a instituição Sped da forma na filial.</summary>
    public int? IdInstituicaoFinanceiraFiscal { get; set; }

    /// <summary>FormaTipo (CartaoCredito/CartaoDebito). Q9: o setter do legado força 1 parcela no débito.</summary>
    public FormaPagtoTipo FormaTipo
    {
        get => formaTipo;
        set
        {
            formaTipo = value;
            if (value == FormaPagtoTipo.CartaoDebito)
                NumeroParcelas = 1;
        }
    }

    /// <summary>
    /// Atribuição direta do campo, sem a regra do débito: é o que a montagem pelo cadastro faz no legado
    /// (Assimilar: <c>this.formaTipo = fp.IdTipoFormaPagamento</c>).
    /// </summary>
    public void AtribuirFormaTipo(FormaPagtoTipo tipo) => formaTipo = tipo;

    /// <summary>Tipo: Credito quando FormaTipo = CartaoCredito; senão Debito.</summary>
    public TipoCartao Tipo => FormaTipo == FormaPagtoTipo.CartaoCredito ? TipoCartao.Credito : TipoCartao.Debito;
}
