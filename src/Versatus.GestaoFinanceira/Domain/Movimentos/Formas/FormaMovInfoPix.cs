using Versatus.SharedKernel.Enums;

namespace Versatus.GestaoFinanceira.Domain.Movimentos.Formas;

// Origem: servidor/objeto de negócio/gestao.financeira/FormaMovInfoPix.cs (legado). Conta do PIX (OP-E5-22).
public class FormaMovInfoPix : FormaMovInfo
{
    public int IdCaixaBanco { get; set; }
    public int IdInstituicaoFinanceira { get; set; }
    public string? NumeroAutorizacaoPix { get; set; }
    public bool UsaIntegracaoEletronica { get; set; }

    /// <summary>FormaTipo do PIX (PixEstatico/PixDinamico); 0 quando a forma não foi encontrada.</summary>
    public FormaPagtoTipo FormaTipo { get; set; }

    /// <summary>Tipo: Estatico quando FormaTipo = PixEstatico; senão Dinamico.</summary>
    public TipoPix Tipo => FormaTipo == FormaPagtoTipo.PixEstatico ? TipoPix.Estatico : TipoPix.Dinamico;
}
