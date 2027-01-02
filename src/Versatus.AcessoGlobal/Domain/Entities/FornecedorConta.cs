namespace Versatus.AcessoGlobal.Domain.Entities;

/// <summary>
/// Conta bancária do fornecedor (sub-aba 2 Contas). Legado: servidor/objeto de negócio/acesso.global/FornecedorConta.cs.
/// Tabela: GLOFORNECEDORCONTA. Id pelo sequencial "FornecedorConta" (AutoSequencial do legado).
/// </summary>
public class FornecedorConta
{
    public int IdFornecedorConta { get; set; }
    public int IdFornecedor { get; set; }
    public int IdBanco { get; set; }
    public string Agencia { get; set; } = string.Empty;
    public string DigitoAgencia { get; set; } = string.Empty;
    public string ContaCorrente { get; set; } = string.Empty;
    public string DigitoConta { get; set; } = string.Empty;
    public string? TipoConta { get; set; }
    public string? Favorecido { get; set; }
    public string? CpfCnpjFavorecido { get; set; }
    public string? Complemento { get; set; }
}
