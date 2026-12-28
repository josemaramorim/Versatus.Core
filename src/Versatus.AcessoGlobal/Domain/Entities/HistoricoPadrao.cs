using System;

namespace Versatus.AcessoGlobal.Domain.Entities;

/// <summary>
/// Texto de histórico padrão usado pelas operações e pelos itens financeiros (E5-T09b0a, MOD-02).
/// Origem: servidor/objeto de negócio/acesso.global/HistoricoPadrao.cs (legado).
/// Tabela: GloHistoricoPadrao. Spec: docs/spec_fhistoricopadrao.md.
/// </summary>
public class HistoricoPadrao
{
    /// <summary>IDGLOHISTORICOPADRAO — sequencial "HistoricoPadrao" (AutoSequencial do legado).</summary>
    public int IdHistoricoPadrao { get; set; }

    /// <summary>
    /// IDPROCESSO — FK de GLOTIPOENUMERADO (pai 129). Fica <c>int?</c> e não <c>ProcessoOrigem</c> (Regra 19):
    /// o banco tem o 0, o 723 e o 1490, que o enum não tem.
    /// </summary>
    public int? IdProcesso { get; set; }

    public string Descricao { get; set; } = string.Empty;

    public string? TextoPadrao { get; set; }

    /// <summary>Construtor do legado: novo = ativo.</summary>
    public bool Ativo { get; set; } = true;

    // Auditoria (OnBeforeExecutarPersistir:77-93)
    public int? IdUsuarioInclusao { get; set; }
    public DateTime? DataInclusao { get; set; }
    public DateTime? HoraInclusao { get; set; }
    public int? IdUsuarioAlteracao { get; set; }
    public DateTime? DataAlteracao { get; set; }
    public DateTime? HoraAlteracao { get; set; }
}
