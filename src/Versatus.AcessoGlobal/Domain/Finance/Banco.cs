namespace Versatus.AcessoGlobal.Domain.Finance;

/// <summary>
/// Representa as informações de um Banco no sistema.
/// Origem: servidor/objeto de negócio/acesso.global/Banco.cs (legado)
/// Tabela: GloBanco
/// </summary>
public class Banco
{
    public int IdBanco { get; set; }
    
    /// <summary>Código do banco de cobrança (CODIGOBANCOCOBRANCA), não o código do banco (RV-65).</summary>
    public int? CodigoBancoCobranca { get; set; }

    /// <summary>Nome do banco (DESCRICAO).</summary>
    public string Descricao { get; set; } = string.Empty;

    public bool Ativo { get; set; } = true;

    // Auditoria
    public int? IdUsuarioInclusao { get; set; }
    public DateTime? DataInclusao { get; set; }
    public DateTime? HoraInclusao { get; set; }
    public int? IdUsuarioAlteracao { get; set; }
    public DateTime? DataAlteracao { get; set; }
    public DateTime? HoraAlteracao { get; set; }
}
