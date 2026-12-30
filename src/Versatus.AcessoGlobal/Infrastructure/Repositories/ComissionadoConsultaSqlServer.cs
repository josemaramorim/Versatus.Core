using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Versatus.AcessoGlobal.Domain.Services;

namespace Versatus.AcessoGlobal.Infrastructure.Repositories;

/// <summary>SQL parametrizado sobre GLOCOMISSIONADO (PK id + filial), no contexto de leitura.</summary>
public sealed class ComissionadoConsultaSqlServer : IComissionadoConsulta
{
    private readonly AcessoGlobalReadDbContext _read;

    public ComissionadoConsultaSqlServer(AcessoGlobalReadDbContext read)
    {
        _read = read;
    }

    public async Task<bool> ExisteAsync(int idComissionado, int idFilial, CancellationToken ct = default)
    {
        var n = await _read.Database.SqlQuery<int>(
            $"SELECT COUNT(*) AS Value FROM GLOCOMISSIONADO WHERE IDGLOCOMISSIONADO = {idComissionado} AND IDGLOFILIAL = {idFilial}")
            .ToListAsync(ct);
        return n.FirstOrDefault() > 0;
    }

    public async Task<IReadOnlyDictionary<int, string>> NomesAsync(int idFilial, IEnumerable<int> ids, CancellationToken ct = default)
    {
        var lista = ids.Distinct().ToList();
        var nomes = new Dictionary<int, string>();
        foreach (var id in lista)
        {
            var nome = await _read.Database.SqlQuery<string>(
                $"SELECT NOMECOMERCIAL AS Value FROM GLOCOMISSIONADO WHERE IDGLOCOMISSIONADO = {id} AND IDGLOFILIAL = {idFilial}")
                .ToListAsync(ct);
            if (nome.Count > 0)
                nomes[id] = nome[0];
        }
        return nomes;
    }
}
