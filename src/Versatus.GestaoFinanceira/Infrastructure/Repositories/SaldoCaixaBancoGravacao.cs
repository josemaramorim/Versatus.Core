using System.Data;
using System.Text;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Versatus.GestaoFinanceira.Domain.Bancos;
using Versatus.GestaoFinanceira.Domain.Repositories;
using Versatus.GestaoFinanceira.Domain.Services;
using Versatus.SharedKernel.Enums;

namespace Versatus.GestaoFinanceira.Infrastructure.Repositories;

// Origem: acesso.global/Saldo/SaldoItem.cs (PersistirData 71-91, PersistirDatasPosteriores 96-105, InserirSaldoItem 39-53,
// GetCamposValores 111-125, GetWhereData 159-167) e acesso.global/Saldo/Helpers/SaldoCaixaHelper.cs (InsertSaldo 760-776,
// GetWhereUpdateSaldo 781-787, UpdateSaldoCaixaBanco 880-908, GetValorChequePendenteContaBancaria 913-930,
// AddSaldoCaixaBanco 935-948, GetFiltroRecalculoSaldo 953-1010, GetSaldosPersistidos 1059-1127,
// ZerarSaldoFinanceiro 1132-1190). Cobre (E5-T06a): OP-E5-11, OP-E5-13.
//
// Os SQL são os do legado, com os valores por parâmetro em vez de texto (o legado formatava o double — DÚVIDA-E5-4).
// Tudo pelo contexto de ESCRITA, para enxergar o que a transação do handler já gravou.
public sealed class SaldoCaixaBancoGravacao(GestaoFinanceiraDbContext context) : ISaldoCaixaBancoGravacao
{
    private const int Caixa = (int)ContaTipo.Caixa;   // 175
    private const int Banco = (int)ContaTipo.Banco;   // 176
    private const int Normal = (int)SituacaoMovimento.Normal;   // 288
    private const int MovimentoChequeEmitido = 500;

    // As colunas que o motor de saldo (CALC-E5-04/05) pode devolver — nomes que vão para o texto do SQL.
    private static readonly HashSet<string> Colunas =
    [
        SaldoCaixaBancoCalculo.Saldo, SaldoCaixaBancoCalculo.CreditoPendente, SaldoCaixaBancoCalculo.DebitoPendente,
        SaldoCaixaBancoCalculo.ChequePendente, SaldoCaixaBancoCalculo.TotalCredito, SaldoCaixaBancoCalculo.TotalDebito,
        SaldoCaixaBancoCalculo.TotalCreditoConciliado, SaldoCaixaBancoCalculo.TotalDebitoConciliado,
        SaldoCaixaBancoCalculo.SaldoAnterior, SaldoCaixaBancoCalculo.SaldoAnteriorConciliado
    ];

    public Task<IDbContextTransaction> IniciarTransacaoAsync(CancellationToken cancellationToken = default)
        => context.Database.BeginTransactionAsync(cancellationToken);

    public Task<int> SomarNaDataAsync(ItemSaldoCaixa item, IReadOnlyDictionary<string, decimal> valores, CancellationToken cancellationToken = default)
        => Somar(item, valores, "=", cancellationToken);

    public Task SomarNasDatasPosterioresAsync(ItemSaldoCaixa item, IReadOnlyDictionary<string, decimal> saldos, CancellationToken cancellationToken = default)
        => Somar(item, saldos, ">", cancellationToken);

    // UPDATE {tabela} SET col = col + v, … WHERE IdGloFilial = f AND IdFinCaixaBanco = c [AND DATASALDO {op} 'yyyy-MM-dd']
    private Task<int> Somar(ItemSaldoCaixa item, IReadOnlyDictionary<string, decimal> valores, string operador, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(item);
        ArgumentNullException.ThrowIfNull(valores);

        var parametros = new List<SqlParameter>();
        var set = new StringBuilder();
        foreach (var (coluna, valor) in valores)
        {
            if (!Colunas.Contains(coluna))
                throw new ArgumentException($"Coluna de saldo desconhecida: {coluna}.", nameof(valores));

            var nome = "@v" + parametros.Count;
            if (set.Length > 0)
                set.Append(", ");
            set.Append(coluna).Append(" = ").Append(coluna).Append(" + ").Append(nome);
            parametros.Add(Numero(nome, valor));
        }

        var sql = new StringBuilder("UPDATE ").Append(item.Tabela).Append(" SET ").Append(set)
            .Append(" WHERE IdGloFilial = @filial AND IdFinCaixaBanco = @caixa");
        parametros.Add(new SqlParameter("@filial", item.IdFilial));
        parametros.Add(new SqlParameter("@caixa", item.IdCaixaBanco));

        if (item.TemData)
        {
            // GetDataDb: '{0:yyyy-MM-dd}' — só a data
            sql.Append(" AND DATASALDO ").Append(operador).Append(" @data");
            parametros.Add(new SqlParameter("@data", SqlDbType.DateTime) { Value = item.Data.Date });
        }

        return context.Database.ExecuteSqlRawAsync(sql.ToString(), parametros, cancellationToken);
    }

    public Task<SaldoCaixaBanco?> ObterLinhaAnteriorAsync(int idFilial, int idCaixaBanco, DateTime data, CancellationToken cancellationToken = default)
        => context.SaldosCaixaBanco.AsNoTracking()
            .Where(x => x.IdFilial == idFilial && x.IdCaixaBanco == idCaixaBanco && x.DataSaldo < data)
            .OrderByDescending(x => x.DataSaldo)
            .FirstOrDefaultAsync(cancellationToken);

    public Task InserirLinhaAsync(SaldoCaixaBanco linha, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(linha);

        return context.Database.ExecuteSqlRawAsync("""
            INSERT INTO FINSALDOCAIXABANCO (IDFINCAIXABANCO, IDGLOFILIAL, DATASALDO, SALDOANTERIOR, TOTALDEBITO, TOTALCREDITO, CONFERIDO, SALDOANTERIORCONCILIADO, TOTALDEBITOCONCILIADO, TOTALCREDITOCONCILIADO)
            VALUES (@caixa, @filial, @data, @saldoAnterior, @totalDebito, @totalCredito, @conferido, @saldoAnteriorConciliado, @totalDebitoConciliado, @totalCreditoConciliado)
            """,
            [
                new SqlParameter("@caixa", linha.IdCaixaBanco),
                new SqlParameter("@filial", linha.IdFilial),
                new SqlParameter("@data", SqlDbType.DateTime) { Value = linha.DataSaldo },
                Numero("@saldoAnterior", linha.SaldoAnterior),
                Numero("@totalDebito", linha.TotalDebito),
                Numero("@totalCredito", linha.TotalCredito),
                new SqlParameter("@conferido", SqlDbType.SmallInt) { Value = linha.Conferido ? (short)1 : (short)0 },
                Numero("@saldoAnteriorConciliado", linha.SaldoAnteriorConciliado),
                Numero("@totalDebitoConciliado", linha.TotalDebitoConciliado),
                Numero("@totalCreditoConciliado", linha.TotalCreditoConciliado)
            ],
            cancellationToken);
    }

    // ---- Recálculo (OP-E5-13) -------------------------------------------------------------------------

    public async Task<IReadOnlyList<SaldoPersistidoRecalculo>> ListarSaldosPersistidosAsync(int idFilial, FiltroRecalculoSaldo filtro,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(filtro);
        if (filtro.Data is null)
            return [];

        var sql = new StringBuilder("""
            SELECT DISTINCT(FINSALDOCAIXABANCO.IDFINCAIXABANCO) AS IDFINCAIXABANCO,
            FINSALDOCAIXABANCO.IDGLOFILIAL,
            FINCAIXABANCO.IDTIPOCONTA,
            ((FINSALDOCAIXABANCO.SALDOANTERIOR + FINSALDOCAIXABANCO.TOTALCREDITO) - FINSALDOCAIXABANCO.TOTALDEBITO) AS SALDOANTERIOR,
            ((FINSALDOCAIXABANCO.SALDOANTERIORCONCILIADO + FINSALDOCAIXABANCO.TOTALCREDITOCONCILIADO) - FINSALDOCAIXABANCO.TOTALDEBITOCONCILIADO) AS SALDOANTERIORCONCILIADO,
             ISNULL((SELECT SUM(FSC.TOTALCREDITO - FSC.TOTALCREDITOCONCILIADO)
            FROM FINSALDOCAIXABANCO AS FSC
            WHERE FSC.IDFINCAIXABANCO = FINSALDOCAIXABANCO.IDFINCAIXABANCO AND
            FSC.IDGLOFILIAL = FINSALDOCAIXABANCO.IDGLOFILIAL AND
            FSC.DATASALDO < @data), 0) AS TOTALCREDITOPENDENTE,
             ISNULL((SELECT SUM(FSD.TOTALDEBITO - FSD.TOTALDEBITOCONCILIADO)
            FROM FINSALDOCAIXABANCO AS FSD
            WHERE FSD.IDFINCAIXABANCO = FINSALDOCAIXABANCO.IDFINCAIXABANCO AND
            FSD.IDGLOFILIAL = FINSALDOCAIXABANCO.IDGLOFILIAL AND
            FSD.DATASALDO < @data), 0) AS TOTALDEBITOPENDENTE
            FROM FINSALDOCAIXABANCO
            INNER JOIN FINCAIXABANCO ON (FINSALDOCAIXABANCO.IDFINCAIXABANCO = FINCAIXABANCO.IDFINCAIXABANCO AND
            FINSALDOCAIXABANCO.IDGLOFILIAL = FINCAIXABANCO.IDGLOFILIAL)
            WHERE FINSALDOCAIXABANCO.IDGLOFILIAL = @filial AND
            FINSALDOCAIXABANCO.DATASALDO = (SELECT MAX(FSM.DATASALDO) FROM FINSALDOCAIXABANCO AS FSM
            WHERE FSM.IDFINCAIXABANCO = FINSALDOCAIXABANCO.IDFINCAIXABANCO AND
            FSM.IDGLOFILIAL = FINSALDOCAIXABANCO.IDGLOFILIAL AND
            FSM.DATASALDO < @data)
            """);
        var parametros = new List<SqlParameter> { new("@filial", idFilial), Data("@data", filtro.Data.Value) };
        FiltroConta(sql, parametros, filtro, "FINSALDOCAIXABANCO.IDFINCAIXABANCO", "FINCAIXABANCO.IDTIPOCONTA");
        sql.Append("\r\nORDER BY FINSALDOCAIXABANCO.IDFINCAIXABANCO ASC,\r\nFINSALDOCAIXABANCO.IDGLOFILIAL ASC");

        var linhas = await context.Database.SqlQueryRaw<SaldoPersistidoLinha>(sql.ToString(), parametros.ToArray<object>())
            .ToListAsync(cancellationToken);

        // SaldoRecalculoData.AddSaldoPersistido: Convert.ToDouble — uma coluna NULL derruba o recálculo no legado
        return linhas.Select(l => new SaldoPersistidoRecalculo(l.IDFINCAIXABANCO, (ContaTipo)l.IDTIPOCONTA,
            Valor(l.SALDOANTERIOR, nameof(l.SALDOANTERIOR)), Valor(l.SALDOANTERIORCONCILIADO, nameof(l.SALDOANTERIORCONCILIADO)),
            Valor(l.TOTALCREDITOPENDENTE, nameof(l.TOTALCREDITOPENDENTE)), Valor(l.TOTALDEBITOPENDENTE, nameof(l.TOTALDEBITOPENDENTE)))).ToList();
    }

    public async Task ZerarSaldoFinanceiroAsync(int idFilial, FiltroRecalculoSaldo filtro, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(filtro);

        // FINCAIXABANCO.SALDO
        var sql = new StringBuilder("UPDATE FINCAIXABANCO SET SALDO = 0 WHERE IDGLOFILIAL = @filial");
        var parametros = new List<SqlParameter> { new("@filial", idFilial) };
        if (filtro.IdCaixaBanco is { } idCaixa)
        {
            sql.Append("\r\nAND IDFINCAIXABANCO = @caixa");
            parametros.Add(new SqlParameter("@caixa", idCaixa));
        }

        if (filtro.TodoCaixa && !filtro.TodoBanco)
            sql.Append("\r\nAND IDTIPOCONTA = ").Append(Caixa);

        if (filtro.TodoBanco && !filtro.TodoCaixa)
            sql.Append("\r\nAND IDTIPOCONTA = ").Append(Banco);

        await context.Database.ExecuteSqlRawAsync(sql.ToString(), parametros, cancellationToken);

        // FINCONTABANCARIA: só com um caixa/banco específico ou com "Todos contas banco"
        if (filtro.IdCaixaBanco is not null || filtro.TodoBanco)
        {
            sql = new StringBuilder("UPDATE FINCONTABANCARIA SET CREDITOPENDENTE = 0, DEBITOPENDENTE = 0, CHEQUEPENDENTE = 0 WHERE IDGLOFILIAL = @filial");
            parametros = [new SqlParameter("@filial", idFilial)];
            if (filtro.IdCaixaBanco is { } id)
            {
                sql.Append("\r\nAND IDFINCAIXABANCO = @caixa");
                parametros.Add(new SqlParameter("@caixa", id));
            }

            await context.Database.ExecuteSqlRawAsync(sql.ToString(), parametros, cancellationToken);
        }

        // FINSALDOCAIXABANCO
        sql = new StringBuilder("DELETE FROM FINSALDOCAIXABANCO");
        string? sFiltro = null;
        if (!filtro.TodasContas)
        {
            sql = new StringBuilder("DELETE FINSALDOCAIXABANCO\r\nFROM FINSALDOCAIXABANCO\r\n")
                .Append("INNER JOIN FINCAIXABANCO ON (FINSALDOCAIXABANCO.IDFINCAIXABANCO = FINCAIXABANCO.IDFINCAIXABANCO AND\r\n")
                .Append("FINSALDOCAIXABANCO.IDGLOFILIAL = FINCAIXABANCO.IDGLOFILIAL)\r\n");

            if (filtro.TodoCaixa && !filtro.TodoBanco)
                sFiltro = "FINCAIXABANCO.IDTIPOCONTA = " + Caixa;

            if (!filtro.TodoCaixa && filtro.TodoBanco)
                sFiltro = "FINCAIXABANCO.IDTIPOCONTA = " + Banco;
        }

        sql.Append("\r\nWHERE FINSALDOCAIXABANCO.IDGLOFILIAL = @filial");
        parametros = [new SqlParameter("@filial", idFilial)];

        if (!string.IsNullOrEmpty(sFiltro))
            sql.Append("\r\nAND ").Append(sFiltro);

        if (filtro.IdCaixaBanco is { } idSaldo)
        {
            sql.Append("\r\nAND FINSALDOCAIXABANCO.IDFINCAIXABANCO = @caixa");
            parametros.Add(new SqlParameter("@caixa", idSaldo));
        }

        if (filtro.Data is { } data)
        {
            sql.Append("\r\nAND FINSALDOCAIXABANCO.DATASALDO >= @data");
            parametros.Add(Data("@data", data));
        }

        await context.Database.ExecuteSqlRawAsync(sql.ToString(), parametros, cancellationToken);
    }

    public async Task<IReadOnlyList<LinhaMovimentoRecalculo>> ListarMovimentosRecalculoAsync(int idFilial, FiltroRecalculoSaldo filtro,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(filtro);

        var parametros = new List<SqlParameter> { new("@filial", idFilial) };
        if (filtro.IdCaixaBanco is { } idCaixa)
            parametros.Add(new SqlParameter("@caixa", idCaixa));
        if (filtro.Data is { } data)
            parametros.Add(Data("@data", data));

        // Movimentos Normal pela data do movimento como não conciliados …
        var s = new StringBuilder("""
            SELECT FM1.IDFINCAIXABANCO AS IDFINCAIXABANCO,
            FM1.IDGLOFILIAL AS IDGLOFILIAL,
            FM1.DATAMOVIMENTO AS DATAMOVIMENTO,
            FM1.IDNATUREZA AS IDNATUREZA,
            FCX1.IDTIPOCONTA AS IDTIPOCONTA,
            0 AS CONCILIADO,
            FM1.VALOR
            FROM FINMOVIMENTO AS FM1
            INNER JOIN FINCAIXABANCO AS FCX1 ON (FM1.IDFINCAIXABANCO = FCX1.IDFINCAIXABANCO AND
            FM1.IDGLOFILIAL = FCX1.IDGLOFILIAL)
            WHERE FM1.IDSITUACAO =
            """).Append(Normal).Append(" AND\r\nFM1.IDGLOFILIAL = @filial");
        FiltroConta(s, null, filtro, "FCX1.IDFINCAIXABANCO", "FCX1.IDTIPOCONTA");
        if (filtro.Data is not null)
            s.Append("\r\nAND FM1.DATAMOVIMENTO >= @data");

        // … UNION ALL os conciliados pela data de conciliação
        s.Append("\r\nUNION ALL\r\n").Append("""
            SELECT FM2.IDFINCAIXABANCO AS IDFINCAIXABANCO,
            FM2.IDGLOFILIAL AS IDGLOFILIAL,
            FM2.DATACONCILIACAO AS DATAMOVIMENTO,
            FM2.IDNATUREZA AS IDNATUREZA,
            FCX2.IDTIPOCONTA AS IDTIPOCONTA,
            1 AS CONCILIADO,
            FM2.VALOR
            FROM FINMOVIMENTO AS FM2
            INNER JOIN FINCAIXABANCO AS FCX2 ON (FM2.IDFINCAIXABANCO = FCX2.IDFINCAIXABANCO AND
            FM2.IDGLOFILIAL = FCX2.IDGLOFILIAL)
            WHERE FM2.IDSITUACAO =
            """).Append(Normal).Append(" AND\r\nFM2.CONCILIADO = 1 AND\r\nFM2.DATACONCILIACAO IS NOT NULL AND\r\nFM2.IDGLOFILIAL = @filial");
        FiltroConta(s, null, filtro, "FCX2.IDFINCAIXABANCO", "FCX2.IDTIPOCONTA");
        if (filtro.Data is not null)
            s.Append("\r\nAND FM2.DATACONCILIACAO >= @data");

        var sql = new StringBuilder("SELECT MOVIMENTO.IDFINCAIXABANCO,\r\n MOVIMENTO.IDGLOFILIAL,\r\nMOVIMENTO.DATAMOVIMENTO,\r\nMOVIMENTO.IDNATUREZA,\r\n")
            .Append("MOVIMENTO.CONCILIADO,\r\nMOVIMENTO.IDTIPOCONTA,\r\nSUM(MOVIMENTO.VALOR) AS VALOR\r\n")
            .Append("FROM (").Append(s).Append(") AS MOVIMENTO\r\n")
            .Append("GROUP BY MOVIMENTO.IDFINCAIXABANCO,\r\nMOVIMENTO.IDGLOFILIAL,\r\nMOVIMENTO.DATAMOVIMENTO,\r\nMOVIMENTO.IDNATUREZA,\r\n")
            .Append("MOVIMENTO.IDTIPOCONTA,\r\nMOVIMENTO.CONCILIADO\r\n")
            .Append("ORDER BY MOVIMENTO.IDFINCAIXABANCO,\r\nMOVIMENTO.IDGLOFILIAL,\r\nMOVIMENTO.DATAMOVIMENTO,\r\nMOVIMENTO.IDNATUREZA,\r\nMOVIMENTO.CONCILIADO");

        var linhas = await context.Database.SqlQueryRaw<MovimentoRecalculoLinha>(sql.ToString(), parametros.ToArray<object>())
            .ToListAsync(cancellationToken);

        return linhas.Select(l => new LinhaMovimentoRecalculo(l.IDFINCAIXABANCO, l.DATAMOVIMENTO, (NaturezaTipo)l.IDNATUREZA,
            l.CONCILIADO != 0, (ContaTipo)l.IDTIPOCONTA, Valor(l.VALOR, nameof(l.VALOR)))).ToList();
    }

    public async Task AtualizarCaixaBancoAsync(int idFilial, AtualizarCaixaBanco passo, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(passo);

        // Atualizar o saldo do caixa
        await context.Database.ExecuteSqlRawAsync(
            "UPDATE FINCAIXABANCO SET SALDO = @saldo WHERE FINCAIXABANCO.IDFINCAIXABANCO = @caixa AND FINCAIXABANCO.IDGLOFILIAL = @filial",
            [Numero("@saldo", passo.Saldo), new SqlParameter("@caixa", passo.IdCaixaBanco), new SqlParameter("@filial", idFilial)],
            cancellationToken);

        if (passo.TipoConta == ContaTipo.Caixa)
            return;

        // Verificar o valor de cheque
        var cheque = await context.Database.SqlQueryRaw<decimal>("""
            SELECT ISNULL(SUM(FINMOVIMENTO.VALOR), 0) AS Value
            FROM FINMOVIMENTO
            WHERE FINMOVIMENTO.IDSITUACAO = 288 AND
            FINMOVIMENTO.CONCILIADO = 0 AND
            FINMOVIMENTO.IDPROCESSOORIGEM = 500 AND
            FINMOVIMENTO.IDGLOFILIAL = @filial AND
            FINMOVIMENTO.IDFINCAIXABANCO = @caixa
            """, new SqlParameter("@filial", idFilial), new SqlParameter("@caixa", passo.IdCaixaBanco))
            .ToListAsync(cancellationToken);

        // Atualizar o saldo conta bancaria
        await context.Database.ExecuteSqlRawAsync(
            "UPDATE FINCONTABANCARIA SET CREDITOPENDENTE = @credito, DEBITOPENDENTE = @debito, CHEQUEPENDENTE = @cheque WHERE IDFINCAIXABANCO = @caixa AND IDGLOFILIAL = @filial",
            [
                Numero("@credito", passo.CreditoPendente), Numero("@debito", passo.DebitoPendente), Numero("@cheque", cheque.Single()),
                new SqlParameter("@caixa", passo.IdCaixaBanco), new SqlParameter("@filial", idFilial)
            ],
            cancellationToken);
    }

    // ---- auxiliares ---------------------------------------------------------------------------------------

    // Filtro de conta comum aos SQL do recálculo: caixa/banco específico, senão só caixas ou só bancos.
    private static void FiltroConta(StringBuilder sql, List<SqlParameter>? parametros, FiltroRecalculoSaldo filtro, string colunaCaixa, string colunaTipo)
    {
        if (filtro.IdCaixaBanco is { } idCaixa)
        {
            sql.Append("\r\nAND ").Append(colunaCaixa).Append(" = @caixa");
            parametros?.Add(new SqlParameter("@caixa", idCaixa));
            return;
        }

        if (filtro.TodoCaixa && !filtro.TodoBanco)
            sql.Append("\r\nAND ").Append(colunaTipo).Append(" = ").Append(Caixa);

        if (!filtro.TodoCaixa && filtro.TodoBanco)
            sql.Append("\r\nAND ").Append(colunaTipo).Append(" = ").Append(Banco);
    }

    private static SqlParameter Numero(string nome, decimal? valor)
        => new(nome, SqlDbType.Decimal) { Precision = 23, Scale = 8, Value = (object?)valor ?? DBNull.Value };

    private static SqlParameter Data(string nome, DateTime data) => new(nome, SqlDbType.DateTime) { Value = data };

    private static decimal Valor(decimal? v, string coluna)
        => v ?? throw new InvalidCastException($"O recálculo do saldo encontrou {coluna} nulo (Convert.ToDouble(DBNull) no legado).");

    private sealed class SaldoPersistidoLinha
    {
        public int IDFINCAIXABANCO { get; set; }
        public int IDGLOFILIAL { get; set; }
        public int IDTIPOCONTA { get; set; }
        public decimal? SALDOANTERIOR { get; set; }
        public decimal? SALDOANTERIORCONCILIADO { get; set; }
        public decimal? TOTALCREDITOPENDENTE { get; set; }
        public decimal? TOTALDEBITOPENDENTE { get; set; }
    }

    private sealed class MovimentoRecalculoLinha
    {
        public int IDFINCAIXABANCO { get; set; }
        public int IDGLOFILIAL { get; set; }
        public DateTime DATAMOVIMENTO { get; set; }
        public int IDNATUREZA { get; set; }
        public int CONCILIADO { get; set; }
        public int IDTIPOCONTA { get; set; }
        public decimal? VALOR { get; set; }
    }
}
