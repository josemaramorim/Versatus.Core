namespace Versatus.GestaoFinanceira.Domain.Movimentos.Formas;

// Origem: IFormaMovInfoCheque (legado), comum a FormaMovInfoChequeCliente e FormaMovInfoChequeEmpresa.
// Os cheques são dados transitórios (ChequeLista do legado); a gravação do cheque é do épico E9.
public abstract class FormaMovInfoCheque : FormaMovInfo
{
    public List<ChequeForma> Cheques { get; set; } = [];

    /// <summary>ChequeLista.DataVencimento: campo próprio da lista (não altera os cheques).</summary>
    public DateTime DataVencimento { get; set; }
}

/// <summary>Origem: servidor/objeto de negócio/gestao.financeira/FormaMovInfoChequeCliente.cs (legado). Cheques recebidos.</summary>
public class FormaMovInfoChequeCliente : FormaMovInfoCheque
{
}

/// <summary>Origem: servidor/objeto de negócio/gestao.financeira/FormaMovInfoChequeEmpresa.cs (legado). Cheques emitidos.</summary>
public class FormaMovInfoChequeEmpresa : FormaMovInfoCheque
{
}

/// <summary>
/// Os campos do ICheque (legado, gestao.financeira/Cheque.cs) que as formas leem e que a cópia da distribuição
/// preenche. No legado, trocar IdCaixaBanco (cheque emitido) carrega banco, agência e conta da conta bancária
/// (SetInfoCaixaBanco) — isso é do E9; aqui quem monta o cheque informa IdBanco e Agencia.
/// </summary>
public class ChequeForma
{
    public int IdBanco { get; set; }
    public int IdCaixaBanco { get; set; }
    public int Numero { get; set; }
    public string? Agencia { get; set; }
    public string? NumeroConta { get; set; }
    public string? Titular { get; set; }
    public string? Nominal { get; set; }
    public decimal Valor { get; set; }
    public DateTime DataEmissao { get; set; }
    public DateTime DataVencimento { get; set; }
    public int IdEntidade { get; set; }
}
