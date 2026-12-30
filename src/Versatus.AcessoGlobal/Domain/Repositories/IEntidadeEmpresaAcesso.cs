namespace Versatus.AcessoGlobal.Domain.Repositories;

/// <summary>
/// Acesso do usuário às empresas (VWLUSUARIOEMPRESA = GLOPERFILEMPRESA × GLOPERFILUSUARIO × GLOEMPRESA) — legado
/// Empresa.ValidarEmpresa, Entidade.RetornarListaEmpresa e FEntidade.ValidarExclusaoEmpresa
/// (spec_entidade_cnaes_empresas §3).
/// </summary>
public interface IEntidadeEmpresaAcesso
{
    /// <summary>Grupo da empresa (GLOEMPRESA.IDGLOGRUPO); null se a empresa não existe.</summary>
    Task<int?> GrupoDaEmpresaAsync(int idEmpresa, CancellationToken cancellationToken = default);

    /// <summary>Um perfil do usuário tem a empresa (VAL-EE-03, VAL-EE-06).</summary>
    Task<bool> UsuarioTemEmpresaAsync(int idUsuario, int idEmpresa, CancellationToken cancellationToken = default);

    /// <summary>OP-EE-01: empresas ativas do grupo a que o usuário tem acesso, menos a logada, em ordem de id.</summary>
    Task<IReadOnlyList<int>> OutrasEmpresasDoGrupoAsync(int idGrupo, int idUsuario, int idEmpresaLogada, CancellationToken cancellationToken = default);
}
