namespace Versatus.AcessoGlobal.Domain.DTOs;

// Rotina "Cliente SPC" (FClienteSPC, rotina 162) — docs/spec_entidade_cliente_parte4.md. Enumerados como o código do
// GLOTIPOENUMERADO (Regra 19).

/// <summary>Uma linha do histórico (OP-SPC-06): classe interna ClienteSel do legado.</summary>
public sealed record ClienteSpcHistoricoDto(int IdClienteSpc, int TipoSpc, DateTime Data, int MeioSpc, string? Observacao, string Usuario);

/// <summary>O que o Ir mostra (OP-SPC-07): conceito atual, situação e histórico.</summary>
public sealed record ClienteSpcDadosDto(
    int IdCliente, string Nome, int? IdConceitoAtual, string? ConceitoAtual, int SituacaoSpc, IReadOnlyList<ClienteSpcHistoricoDto> Historico);

/// <summary>Os valores padrão do lançamento novo (OP-SPC-01 e OP-SPC-02).</summary>
public sealed record ClienteSpcSugestaoDto(DateTime Data, int MeioSpc, bool Restricao, int? IdConceito);

/// <summary>Lançamento novo. Data, meio, usuário e inclusão são do servidor (CL4-D2).</summary>
public sealed class SalvarClienteSpcDto
{
    public int IdCliente { get; set; }
    public int? TipoSpc { get; set; }
    public bool Restricao { get; set; }
    public int? IdConceito { get; set; }
    public string? Observacao { get; set; }
}
