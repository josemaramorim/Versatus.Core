using Microsoft.EntityFrameworkCore;
using Versatus.AcessoGlobal.Domain.Repositories;

namespace Versatus.AcessoGlobal.Infrastructure.Repositories;

/// <summary>SQL parametrizado sobre VWLUSUARIOEMPRESA e GLOEMPRESA, no contexto de leitura.</summary>
public sealed class EntidadeEmpresaAcesso : IEntidadeEmpresaAcesso
{
    private readonly AcessoGlobalReadDbContext _read;

    public EntidadeEmpresaAcesso(AcessoGlobalReadDbContext read)
    {
        _read = read;
    }

    public async Task<int?> GrupoDaEmpresaAsync(int idEmpresa, CancellationToken cancellationToken = default)
    {
        var grupos = await _read.Database.SqlQuery<int>(
            $"SELECT IDGLOGRUPO AS Value FROM GLOEMPRESA WHERE IDGLOEMPRESA = {idEmpresa}").ToListAsync(cancellationToken);
        return grupos.Count > 0 ? grupos[0] : null;
    }

    public async Task<bool> UsuarioTemEmpresaAsync(int idUsuario, int idEmpresa, CancellationToken cancellationToken = default)
    {
        var n = await _read.Database.SqlQuery<int>(
            $"SELECT COUNT(*) AS Value FROM VWLUSUARIOEMPRESA WHERE IDGLOEMPRESA = {idEmpresa} AND IDGLOUSUARIO = {idUsuario}")
            .ToListAsync(cancellationToken);
        return n.FirstOrDefault() > 0;
    }

    public async Task<IReadOnlyList<int>> OutrasEmpresasDoGrupoAsync(int idGrupo, int idUsuario, int idEmpresaLogada,
        CancellationToken cancellationToken = default)
        => await _read.Database.SqlQuery<int>(
            $"SELECT IDGLOEMPRESA AS Value FROM VWLUSUARIOEMPRESA WHERE IDGLOGRUPO = {idGrupo} AND IDGLOUSUARIO = {idUsuario} AND IDGLOEMPRESA <> {idEmpresaLogada} AND ATIVO = 1 ORDER BY IDGLOEMPRESA")
            .ToListAsync(cancellationToken);
}
