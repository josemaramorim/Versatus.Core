using Versatus.AcessoGlobal.Domain.Location;

namespace Versatus.AcessoGlobal.Domain.Entities;

/// <summary>
/// CNAE da entidade jurídica (GLOENTIDADEJURIDICACNAE) — legado EntidadeJuridicaCnae.cs. Spec
/// docs/spec_entidade_cnaes_empresas.md §2. A FK do banco é para GLOENTIDADEJURIDICA.
/// </summary>
public class EntidadeJuridicaCnae
{
    public int IdEntidadeJuridicaCnae { get; set; }
    public int IdEntidade { get; set; }
    public int IdCnae { get; set; }
    public bool CnaePrincipal { get; set; } // construtor do legado: false

    public Cnae? Cnae { get; set; }
}
