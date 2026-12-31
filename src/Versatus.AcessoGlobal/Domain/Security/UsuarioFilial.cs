namespace Versatus.AcessoGlobal.Domain.Security;

/// <summary>
/// Filial a que um usuário tem acesso (IUsuario.Filiais no legado). Tabela: GloUsuarioFilial (PK usuário + filial +
/// empresa). Só leitura no sistema novo: usada na exclusão da filial do cliente (spec_entidade_cliente_parte3 VAL-CF-03).
/// </summary>
public class UsuarioFilial
{
    public int IdUsuario { get; set; }
    public int IdFilial { get; set; }
    public int IdEmpresa { get; set; }
}
