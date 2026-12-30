namespace Versatus.AcessoGlobal.Domain.Classification;

/// <summary>
/// Categoria (GLOCATEGORIA) — legado acesso.global/Categoria.cs. Rotina 9 (FCategoria), no cadastro em grade.
/// Spec docs/spec_cadastro_categoria.md.
/// </summary>
public class Categoria
{
    /// <summary>
    /// Identificador único (IdCategoria).
    /// </summary>
    public int IdCategoria { get; set; }

    /// <summary>
    /// Chave estrangeira para a Categoria pai (autorrelacionamento).
    /// </summary>
    public int? IdCategoriaPai { get; set; }

    /// <summary>
    /// Descrição da categoria (CT-D4: o nome do legado).
    /// </summary>
    public string Descricao { get; set; } = string.Empty;

    /// <summary>
    /// SinteticoAnalitico (GLOTIPOENUMERADO pai 32): 33 Sintética, 34 Analítica. Nasce Analítica (construtor do legado).
    /// </summary>
    public int IdSinteticoAnalitico { get; set; } = 34;

    /// <summary>
    /// Define se a categoria está ativa.
    /// </summary>
    public bool Ativo { get; set; } = true;

    // Relacionamentos
    public Categoria? CategoriaPai { get; set; }
    public ICollection<Categoria> SubCategorias { get; set; } = new List<Categoria>();

    // Metadados de Auditoria
    public int? IdUsuarioInclusao { get; set; }
    public DateTime? DataInclusao { get; set; }
    public DateTime? HoraInclusao { get; set; }
    
    public int? IdUsuarioAlteracao { get; set; }
    public DateTime? DataAlteracao { get; set; }
    public DateTime? HoraAlteracao { get; set; }
}
