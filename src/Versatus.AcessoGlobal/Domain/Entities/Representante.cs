namespace Versatus.AcessoGlobal.Domain.Entities;

/// <summary>
/// Papel Representante da Entidade (GLOREPRESENTANTE) — docs/spec_entidade_representante.md v1.0.
/// Legado: servidor/objeto de negócio/acesso.global/Representante.cs. O id é o da entidade.
/// </summary>
public class Representante
{
    public int IdRepresentante { get; set; }
    public int? IdCategoria { get; set; }
    public bool Ativo { get; set; } = true;
    public int? IdUsuarioInclusao { get; set; }
    public DateTime? DataInclusao { get; set; }
    public DateTime? HoraInclusao { get; set; }
    public int? IdUsuarioAlteracao { get; set; }
    public DateTime? DataAlteracao { get; set; }
    public DateTime? HoraAlteracao { get; set; }
}
