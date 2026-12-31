using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Versatus.AcessoGlobal.Domain.Organization;
using Versatus.AcessoGlobal.Infrastructure;

namespace Versatus.AcessoGlobal.Domain.Services;

public class OrganizacaoService : IOrganizacaoService
{
    private readonly AcessoGlobalDbContext _context;

    public OrganizacaoService(AcessoGlobalDbContext context)
    {
        _context = context;
    }

    public async Task<IEnumerable<Grupo>> ListarGruposAsync(CancellationToken cancellationToken = default)
    {
        return await _context.Grupos.ToListAsync(cancellationToken);
    }

    public async Task<IEnumerable<Empresa>> ListarEmpresasAsync(CancellationToken cancellationToken = default)
    {
        return await _context.Empresas.ToListAsync(cancellationToken);
    }

    /// <summary>Como a vwFilial: ativa quando a filial e a entidade dela estão ativas.</summary>
    public async Task<List<FilialLookupDto>> ListarFiliaisLookupAsync(CancellationToken cancellationToken = default) =>
        await (from f in _context.Filiais.AsNoTracking()
               join e in _context.Entidades.AsNoTracking() on f.IdFilial equals e.IdEntidade
               where f.Ativo && e.Ativo
               orderby f.IdFilial
               select new FilialLookupDto(f.IdFilial, f.IdEmpresa, e.Nome)).ToListAsync(cancellationToken);

    public async Task<IEnumerable<Filial>> ListarFiliaisAsync(CancellationToken cancellationToken = default)
    {
        return await _context.Filiais.ToListAsync(cancellationToken);
    }
}
