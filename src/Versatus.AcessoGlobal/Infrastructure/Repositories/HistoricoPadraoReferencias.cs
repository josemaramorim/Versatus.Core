using System.Collections.Generic;
using System.Data.Common;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Versatus.AcessoGlobal.Domain.Repositories;

namespace Versatus.AcessoGlobal.Infrastructure.Repositories;

/// <summary>
/// HP-D1: lê do próprio banco (sys.foreign_keys) as colunas que apontam para GLOHISTORICOPADRAO e confere,
/// uma a uma, se alguma linha usa o histórico. Assim a conferência acompanha as FKs que os outros módulos
/// tiverem, sem lista fixa no código (22 colunas no banco de dev em 2026-12-28).
/// </summary>
public sealed class HistoricoPadraoReferencias : IHistoricoPadraoReferencias
{
    private const string SqlFks =
        "SELECT OBJECT_NAME(fk.parent_object_id), COL_NAME(fkc.parent_object_id, fkc.parent_column_id) " +
        "FROM sys.foreign_keys fk JOIN sys.foreign_key_columns fkc ON fkc.constraint_object_id = fk.object_id " +
        "WHERE fk.referenced_object_id = OBJECT_ID('GLOHISTORICOPADRAO')";

    private readonly AcessoGlobalReadDbContext _read;

    public HistoricoPadraoReferencias(AcessoGlobalReadDbContext read)
    {
        _read = read;
    }

    public async Task<bool> EmUsoAsync(int idHistoricoPadrao, CancellationToken cancellationToken = default)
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
                await using var r = await cmd.ExecuteReaderAsync(cancellationToken);
                while (await r.ReadAsync(cancellationToken))
                    colunas.Add((r.GetString(0), r.GetString(1)));
            }

            foreach (var (tabela, coluna) in colunas)
            {
                await using var cmd = conexao.CreateCommand();
                // Nomes vêm do catálogo do banco; QUOTENAME evita qualquer injeção.
                cmd.CommandText =
                    "DECLARE @sql nvarchar(400) = N'SELECT CASE WHEN EXISTS (SELECT 1 FROM ' + QUOTENAME(@t) + " +
                    "N' WHERE ' + QUOTENAME(@c) + N' = @id) THEN 1 ELSE 0 END'; " +
                    "EXEC sp_executesql @sql, N'@id int', @id = @id;";
                cmd.Transaction = _read.Database.CurrentTransaction?.GetDbTransaction();
                AdicionarParametro(cmd, "@t", tabela);
                AdicionarParametro(cmd, "@c", coluna);
                AdicionarParametro(cmd, "@id", idHistoricoPadrao);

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
