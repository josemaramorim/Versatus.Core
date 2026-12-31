namespace Versatus.AcessoGlobal.Domain.Entities;

/// <summary>
/// Tipo do lançamento no SPC — legado Projeto.Geral.Enumerado.TipoLancamentoSpc (grupo 565). Banco e enum têm os mesmos
/// códigos (Regra 19, spec_entidade_cliente_parte4 §1).
/// </summary>
public enum TipoLancamentoSpc
{
    Registro = 566,
    Consulta = 567,
    Baixa = 568
}

/// <summary>Meio do lançamento no SPC — legado FormaLancamentoSpc (grupo 569). O snapshot só grava Manual.</summary>
public enum FormaLancamentoSpc
{
    Manual = 570,
    Arquivo = 571
}

/// <summary>Lançamento do cliente no SPC (GLOCLIENTESPC) — legado ClienteSPC.cs. Spec docs/spec_entidade_cliente_parte4.md.</summary>
public class ClienteSpc
{
    public int IdClienteSpc { get; set; }
    public int IdCliente { get; set; }
    public TipoLancamentoSpc TipoSpc { get; set; }
    public FormaLancamentoSpc MeioSpc { get; set; } = FormaLancamentoSpc.Manual;
    public DateTime Data { get; set; }
    public string? Observacao { get; set; }
    public int IdUsuario { get; set; }
    public bool Restricao { get; set; }
    public DateTime? DataInclusao { get; set; }
    public DateTime? HoraInclusao { get; set; }
}
