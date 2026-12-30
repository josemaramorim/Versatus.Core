using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Versatus.AcessoGlobal.Domain.Services;

namespace Versatus.AcessoGlobal.Infrastructure.Repositories;

/// <summary>
/// ValidarTipoAnalitico do legado (ValidacaoSinteticoAnalitico.cs:272-289): a categoria já foi usada em cliente,
/// fornecedor, comissionado (só da filial — RetornarFiltro), transportadora ou instituição financeira.
/// </summary>
public sealed class CategoriaUsoSqlServer : ICategoriaUso
{
    private readonly AcessoGlobalReadDbContext _read;

    public CategoriaUsoSqlServer(AcessoGlobalReadDbContext read)
    {
        _read = read;
    }

    public async Task<bool> UsadaAsync(int idCategoria, int idFilial, CancellationToken ct = default)
    {
        var n = await _read.Database.SqlQuery<int>($"""
            SELECT (SELECT COUNT(*) FROM GLOCLIENTE WHERE IDGLOCATEGORIA = {idCategoria})
                 + (SELECT COUNT(*) FROM GLOFORNECEDOR WHERE IDGLOCATEGORIA = {idCategoria})
                 + (SELECT COUNT(*) FROM GLOCOMISSIONADO WHERE IDGLOCATEGORIA = {idCategoria} AND IDGLOFILIAL = {idFilial})
                 + (SELECT COUNT(*) FROM GLOTRANSPORTADORA WHERE IDGLOCATEGORIA = {idCategoria})
                 + (SELECT COUNT(*) FROM GLOINSTITUICAOFINANCEIRA WHERE IDGLOCATEGORIA = {idCategoria}) AS Value
            """).ToListAsync(ct);
        return n.FirstOrDefault() > 0;
    }
}
