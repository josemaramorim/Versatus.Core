using System;
using System.Collections.Generic;
using System.Data;
using System.Data.Common;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Versatus.Framework.Repositories;
using Versatus.Framework.Sequences;
using Versatus.Infra.Data.Context;

namespace Versatus.Infra.Data.Repositories;

/// <summary>
/// Origem: servidor/framework/servidor.framework/GeradorSequencial.cs — SetSequencial (293-469), GetSequencialPai
/// (46-156), GetWhereSequencialItem (23-41) e RetornarMax (223-255).
///
/// Na transação do chamador: a transação aberta num contexto de escrita de módulo (<see cref="IParticipanteTransacao"/>);
/// sem nenhuma, uma transação própria (ReadCommitted) confirmada no fim, como o legado quando <c>!inTransaction</c>.
/// O incremento é o <c>UPDATE ... SET Numero = Numero + 1</c> do legado: a trava da linha segura o número até o fim
/// da transação, então dois usuários não recebem o mesmo número. Valores vão por parâmetro, não por texto.
/// </summary>
public class SequenciaRepository : ISequenciaRepository, ISequencialManutencao
{
    // SequencialTipo do legado (GLOTIPOENUMERADO): Sistema 230, Empresa 231, Filial 232 — GLOSEQUENCIAL.IDTIPO.
    private const int TipoSistema = 230, TipoEmpresa = 231, TipoFilial = 232;
    private const string NomeSequencial = "Sequencial";

    private readonly VersatusDbContext _context;
    private readonly IReadOnlyList<IParticipanteTransacao> _participantes;

    public SequenciaRepository(VersatusDbContext context, IEnumerable<IParticipanteTransacao> participantes)
    {
        _context = context;
        _participantes = participantes.ToList();
    }

    public Task<int> ProximoAsync(string nomeObjeto, SequencialTipo tipo, int? idEmpresa, int? idFilial, CancellationToken cancellationToken = default)
        => ExecutarAsync(nomeObjeto, tipo, idEmpresa, idFilial, null, cancellationToken);

    public Task<int> DefinirValorAsync(string nomeObjeto, SequencialTipo tipo, int? idEmpresa, int? idFilial, int valor,
        CancellationToken cancellationToken = default)
        => ExecutarAsync(nomeObjeto, tipo, idEmpresa, idFilial, valor, cancellationToken);

    private Task<int> ExecutarAsync(string nomeObjeto, SequencialTipo tipo, int? idEmpresa, int? idFilial, int? valorManual,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrEmpty(nomeObjeto);
        return NaTransacaoAsync(nomeObjeto,
            t => SetSequencialAsync(t, nomeObjeto, tipo, idEmpresa, idFilial, valorManual, cancellationToken), cancellationToken);
    }

    // ---------- ISequencialManutencao (TD-B1, E5-T09b0b: TipoDocumento.UpdateSequencial / RemoverSequencial) ----------

    public Task GarantirAsync(string nomeObjeto, SequencialTipo tipo, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrEmpty(nomeObjeto);
        return NaTransacaoAsync(nomeObjeto, async t =>
        {
            var conexao = t.Connection ?? throw new InvalidOperationException("A transação do sequencial não tem conexão.");
            return await GetSequencialPaiAsync(conexao, t, nomeObjeto, tipo, cancellationToken);
        }, cancellationToken);
    }

    // ObjectMaster.ExecutarExcluir: remove as listas filhas (GLOSEQUENCIALITEM) antes do pai; a FK é NO ACTION.
    public Task RemoverAsync(string nomeObjeto, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrEmpty(nomeObjeto);
        return NaTransacaoAsync(nomeObjeto, async t =>
        {
            var conexao = t.Connection ?? throw new InvalidOperationException("A transação do sequencial não tem conexão.");
            await ExecutarAsync(conexao, t,
                "DELETE FROM GLOSEQUENCIALITEM WHERE IDGLOSEQUENCIAL IN (SELECT IDGLOSEQUENCIAL FROM GLOSEQUENCIAL WHERE NOMEOBJETO = @nome)",
                cancellationToken, [("@nome", nomeObjeto)]);
            return await ExecutarAsync(conexao, t, "DELETE FROM GLOSEQUENCIAL WHERE NOMEOBJETO = @nome",
                cancellationToken, [("@nome", nomeObjeto)]);
        }, cancellationToken);
    }

    // RetornarSequencialIniciado: o primeiro item do sequencial com NUMERO > 0 (sem a linha, ou sem itens, não iniciado)
    public Task<bool> IniciadoAsync(string nomeObjeto, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrEmpty(nomeObjeto);
        return NaTransacaoAsync(nomeObjeto, async t =>
        {
            var conexao = t.Connection ?? throw new InvalidOperationException("A transação do sequencial não tem conexão.");
            var numero = await EscalarAsync(conexao, t,
                "SELECT TOP 1 i.NUMERO FROM GLOSEQUENCIALITEM i JOIN GLOSEQUENCIAL s ON s.IDGLOSEQUENCIAL = i.IDGLOSEQUENCIAL " +
                "WHERE s.NOMEOBJETO = @nome ORDER BY i.IDGLOSEQUENCIALITEM",
                cancellationToken, [("@nome", nomeObjeto)]);
            return numero is not null and not DBNull && Convert.ToInt32(numero) > 0;
        }, cancellationToken);
    }

    // A transação aberta do chamador (um participante), senão a do contexto do framework, senão uma própria.
    private async Task<T> NaTransacaoAsync<T>(string nomeObjeto, Func<DbTransaction, Task<T>> acao, CancellationToken cancellationToken)
    {
        var ativas = _participantes.Select(p => p.TransacaoAtiva).Where(t => t is not null).Distinct().ToList();
        if (ativas.Count > 1)
            throw new InvalidOperationException(
                $"Sequencial '{nomeObjeto}': há mais de uma transação aberta na requisição; não é possível saber em qual gravar o número.");

        if (ativas.Count == 1)
            return await acao(ativas[0]!);

        // Sem transação do chamador: o contexto do framework, na transação dele se houver, senão numa própria
        if (_context.Database.CurrentTransaction is { } atual)
            return await acao(atual.GetDbTransaction());

        await using var propria = await _context.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken);
        var resultado = await acao(propria.GetDbTransaction());
        await propria.CommitAsync(cancellationToken);
        return resultado;
    }

    private static async Task<int> SetSequencialAsync(DbTransaction transacao, string nomeObjeto, SequencialTipo tipo, int? idEmpresa,
        int? idFilial, int? valorManual, CancellationToken cancellationToken)
    {
        var conexao = transacao.Connection ?? throw new InvalidOperationException("A transação do sequencial não tem conexão.");
        var idPai = await GetSequencialPaiAsync(conexao, transacao, nomeObjeto, tipo, cancellationToken);

        // Atualizar o valor do sequencial item
        var (where, parametros) = WhereItem(tipo, idEmpresa, idFilial);
        var atualizadas = await ExecutarAsync(conexao, transacao,
            (valorManual is null ? "UPDATE GLOSEQUENCIALITEM SET NUMERO = NUMERO + 1" : "UPDATE GLOSEQUENCIALITEM SET NUMERO = @valor")
            + " WHERE IDGLOSEQUENCIAL = @pai" + where,
            cancellationToken, [("@pai", idPai), ("@valor", valorManual), .. parametros]);

        if (atualizadas > 0)
        {
            if (valorManual is { } manual)
                return manual;

            var numero = await EscalarAsync(conexao, transacao, "SELECT NUMERO FROM GLOSEQUENCIALITEM WHERE IDGLOSEQUENCIAL = @pai" + where,
                cancellationToken, [("@pai", idPai), .. parametros]);
            return Convert.ToInt32(numero);
        }

        // Item novo: começa em 1 (2 para o próprio "Sequencial", cujo 1 foi o id do pai) — também no valor manual,
        // como o legado (o valor informado não entra no INSERT).
        var proximo = nomeObjeto.Equals(NomeSequencial, StringComparison.Ordinal) ? 2 : 1;
        var idItem = await RetornarMaxAsync(conexao, transacao, "IDGLOSEQUENCIALITEM", "GLOSEQUENCIALITEM", cancellationToken);
        await ExecutarAsync(conexao, transacao,
            "INSERT INTO GLOSEQUENCIALITEM (IDGLOSEQUENCIALITEM, IDGLOSEQUENCIAL, IDGLOEMPRESA, IDGLOFILIAL, NUMERO) VALUES (@item, @pai, @empresa, @filial, @numero)",
            cancellationToken,
            [("@item", idItem), ("@pai", idPai), ("@empresa", tipo == SequencialTipo.Empresa ? idEmpresa : null),
             ("@filial", tipo == SequencialTipo.Filial ? idFilial : null), ("@numero", proximo)]);
        return proximo;
    }

    // GetSequencialPai: o id em GLOSEQUENCIAL; sem ele, MAX + 1, o INSERT com o tipo e o "Sequencial" acompanhando o id.
    private static async Task<int> GetSequencialPaiAsync(DbConnection conexao, DbTransaction transacao, string nomeObjeto, SequencialTipo tipo,
        CancellationToken cancellationToken)
    {
        var existente = await EscalarAsync(conexao, transacao, "SELECT IDGLOSEQUENCIAL FROM GLOSEQUENCIAL WHERE NOMEOBJETO = @nome",
            cancellationToken, [("@nome", nomeObjeto)]);
        if (existente is not null and not DBNull)
            return Convert.ToInt32(existente);

        var id = await RetornarMaxAsync(conexao, transacao, "IDGLOSEQUENCIAL", "GLOSEQUENCIAL", cancellationToken);
        await ExecutarAsync(conexao, transacao,
            "INSERT INTO GLOSEQUENCIAL (IDGLOSEQUENCIAL, NOMEOBJETO, IDTIPO, ALTERA) VALUES (@id, @nome, @tipo, 0)",
            cancellationToken, [("@id", id), ("@nome", nomeObjeto), ("@tipo", IdTipo(tipo))]);

        // Atualiza o próprio registro do sequencial para quem insere diretamente na tabela de sequencial
        await ExecutarAsync(conexao, transacao,
            "UPDATE GLOSEQUENCIALITEM SET NUMERO = @id WHERE IDGLOSEQUENCIAL = (SELECT IDGLOSEQUENCIAL FROM GLOSEQUENCIAL WHERE NOMEOBJETO = @sequencial)",
            cancellationToken, [("@id", id), ("@sequencial", NomeSequencial)]);
        return id;
    }

    private static int IdTipo(SequencialTipo tipo) => tipo switch
    {
        SequencialTipo.Empresa => TipoEmpresa,
        SequencialTipo.Filial => TipoFilial,
        _ => TipoSistema
    };

    // GetWhereSequencialItem (23-41)
    private static (string Where, (string, object?)[] Parametros) WhereItem(SequencialTipo tipo, int? idEmpresa, int? idFilial) => tipo switch
    {
        SequencialTipo.Empresa => (" AND IDGLOEMPRESA = @empresa AND IDGLOFILIAL IS NULL", [("@empresa", idEmpresa)]),
        SequencialTipo.Filial => (" AND IDGLOFILIAL = @filial AND IDGLOEMPRESA IS NULL", [("@filial", idFilial)]),
        _ => ("", [])
    };

    // RetornarMax (223-255): MAX + 1, ou 1 na tabela vazia
    private static async Task<int> RetornarMaxAsync(DbConnection conexao, DbTransaction transacao, string campo, string tabela,
        CancellationToken cancellationToken)
    {
        var max = await EscalarAsync(conexao, transacao, $"SELECT MAX({campo}) FROM {tabela}", cancellationToken, []);
        return max is null or DBNull ? 1 : Convert.ToInt32(max) + 1;
    }

    private static async Task<object?> EscalarAsync(DbConnection conexao, DbTransaction transacao, string sql, CancellationToken cancellationToken,
        (string Nome, object? Valor)[] parametros)
    {
        await using var comando = Comando(conexao, transacao, sql, parametros);
        return await comando.ExecuteScalarAsync(cancellationToken);
    }

    private static async Task<int> ExecutarAsync(DbConnection conexao, DbTransaction transacao, string sql, CancellationToken cancellationToken,
        (string Nome, object? Valor)[] parametros)
    {
        await using var comando = Comando(conexao, transacao, sql, parametros);
        return await comando.ExecuteNonQueryAsync(cancellationToken);
    }

    private static DbCommand Comando(DbConnection conexao, DbTransaction transacao, string sql, (string Nome, object? Valor)[] parametros)
    {
        var comando = conexao.CreateCommand();
        comando.Transaction = transacao;
        comando.CommandText = sql;
        foreach (var (nome, valor) in parametros)
        {
            if (!sql.Contains(nome, StringComparison.Ordinal))
                continue;
            var p = comando.CreateParameter();
            p.ParameterName = nome;
            p.DbType = DbType.Int32;
            if (valor is string)
                p.DbType = DbType.AnsiString;
            p.Value = valor ?? DBNull.Value;
            comando.Parameters.Add(p);
        }
        return comando;
    }
}

/// <summary>Um contexto de escrita de módulo como participante da transação do sequencial.</summary>
public sealed class ParticipanteTransacaoEf<TContext>(TContext context) : IParticipanteTransacao where TContext : DbContext
{
    public DbTransaction? TransacaoAtiva => context.Database.CurrentTransaction?.GetDbTransaction();
}
