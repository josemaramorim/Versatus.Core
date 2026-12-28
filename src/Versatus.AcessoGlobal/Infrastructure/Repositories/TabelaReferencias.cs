using System.Collections.Generic;
using System.Linq;
using System.Data.Common;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Versatus.AcessoGlobal.Domain.Repositories;

namespace Versatus.AcessoGlobal.Infrastructure.Repositories;

/// <summary>
/// Lê do próprio banco (sys.foreign_keys) as colunas que apontam para a tabela e confere, uma a uma, se alguma linha
/// usa o id. Assim a conferência acompanha as FKs que os outros módulos tiverem, sem lista fixa no código.
/// Generalizado do HistoricoPadraoReferencias (E5-T09b0a) na E5-T09b0b.
/// </summary>
public sealed class TabelaReferencias : ITabelaReferencias
{
    private const string SqlFks =
        "SELECT OBJECT_NAME(fk.parent_object_id), COL_NAME(fkc.parent_object_id, fkc.parent_column_id) " +
        "FROM sys.foreign_keys fk JOIN sys.foreign_key_columns fkc ON fkc.constraint_object_id = fk.object_id " +
        "WHERE fk.referenced_object_id = OBJECT_ID(@tabela)";

    private readonly AcessoGlobalReadDbContext _read;

    public TabelaReferencias(AcessoGlobalReadDbContext read)
    {
        _read = read;
    }

    public Task<bool> EmUsoAsync(string tabela, int id, CancellationToken cancellationToken = default)
        => EmUsoAsync(tabela, id, [], cancellationToken);

    public async Task<bool> EmUsoAsync(string tabela, int id, IReadOnlyCollection<string> ignorar,
        CancellationToken cancellationToken = default)
    {
        DbConnection conexao = _read.Database.GetDbConnection();
        bool abriu = conexao.State != System.Data.ConnectionState.Open;
        if (abriu)
            await conexao.OpenAsync(cancellationToken);

        try
        {
            var colunas = new List<(string Tabela, string Coluna)>();
            await using (var cmd = conexao.CreateCommand())
            {
                cmd.CommandText = SqlFks;
                cmd.Transaction = _read.Database.CurrentTransaction?.GetDbTransaction();
                AdicionarParametro(cmd, "@tabela", tabela);
                await using var r = await cmd.ExecuteReaderAsync(cancellationToken);
                while (await r.ReadAsync(cancellationToken))
                    colunas.Add((r.GetString(0), r.GetString(1)));
            }

            foreach (var (tabelaFilha, coluna) in colunas)
            {
                if (ignorar.Contains(tabelaFilha, System.StringComparer.OrdinalIgnoreCase))
                    continue;

                await using var cmd = conexao.CreateCommand();
                // Nomes vêm do catálogo do banco; QUOTENAME evita qualquer injeção.
                cmd.CommandText =
                    "DECLARE @sql nvarchar(400) = N'SELECT CASE WHEN EXISTS (SELECT 1 FROM ' + QUOTENAME(@t) + " +
                    "N' WHERE ' + QUOTENAME(@c) + N' = @id) THEN 1 ELSE 0 END'; " +
                    "EXEC sp_executesql @sql, N'@id int', @id = @id;";
                cmd.Transaction = _read.Database.CurrentTransaction?.GetDbTransaction();
                AdicionarParametro(cmd, "@t", tabelaFilha);
                AdicionarParametro(cmd, "@c", coluna);
                AdicionarParametro(cmd, "@id", id);

                var resultado = await cmd.ExecuteScalarAsync(cancellationToken);
                if (resultado is int usado && usado == 1)
                    return true;
            }

            return false;
        }
        finally
        {
            if (abriu)
                await conexao.CloseAsync();
        }
    }

    private static void AdicionarParametro(DbCommand cmd, string nome, object valor)
    {
        var p = cmd.CreateParameter();
        p.ParameterName = nome;
        p.Value = valor;
        cmd.Parameters.Add(p);
    }
}
