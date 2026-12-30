using Versatus.AcessoGlobal.Domain.Organization;

namespace Versatus.AcessoGlobal.Domain.Entities;

/// <summary>
/// Empresa em que a entidade está disponível (GLOENTIDADEEMPRESA, chave IdEmpresa + IdEntidade) — legado
/// EntidadeEmpresa.cs. Spec docs/spec_entidade_cnaes_empresas.md §3.
/// </summary>
public class EntidadeEmpresa
{
    public int IdEmpresa { get; set; }
    public int IdEntidade { get; set; }
    public bool Ativo { get; set; } = true; // construtor do legado
    public int? IdUsuarioInclusao { get; set; }
    public int? IdUsuarioAlteracao { get; set; }
    public DateTime? DataInclusao { get; set; }
    public DateTime? HoraInclusao { get; set; }
    public DateTime? DataAlteracao { get; set; }
    public DateTime? HoraAlteracao { get; set; }

    public Empresa? Empresa { get; set; }
}
