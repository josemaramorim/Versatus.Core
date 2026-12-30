using System;
using System.Collections.Generic;

namespace Versatus.AcessoGlobal.Domain.Commercial;

/// <summary>
/// ClienteConceito (GLOCLIENTECONCEITO) — legado acesso.global/ClienteConceito.cs (tela FClienteConceito). Rotina 40 (cadastro em grade).
/// Spec docs/spec_cadastros_cliente_grade.md.
/// </summary>
public class ClienteConceito
{
    public int IdClienteConceito { get; set; }
    public string Descricao { get; set; } = string.Empty;
    public bool Ativo { get; set; } = true;
    /// <summary>GLOCLIENTECONCEITOTIPOFORMAPAGTO — os tipos de forma de pagamento do conceito (E9).</summary>
    public List<ClienteConceitoTipoFormaPagamento> TiposFormaPagamento { get; set; } = new();

    // Auditoria (OnBeforeExecutarPersistir)
    public int? IdUsuarioInclusao { get; set; }
    public DateTime? DataInclusao { get; set; }
    public DateTime? HoraInclusao { get; set; }
    public int? IdUsuarioAlteracao { get; set; }
    public DateTime? DataAlteracao { get; set; }
    public DateTime? HoraAlteracao { get; set; }
}
