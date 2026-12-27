using System.Globalization;
using System.Text.RegularExpressions;
using Versatus.GestaoFinanceira.Domain.Bancos;
using Versatus.GestaoFinanceira.Domain.Movimentos;
using Versatus.GestaoFinanceira.Domain.Services;
using Versatus.SharedKernel.Enums;
using static Versatus.GestaoFinanceira.Tests.E5.Parity.GoldenE5;

namespace Versatus.GestaoFinanceira.Tests.E5.Parity;

/// <summary>
/// Paridade do motor de saldo do caixa/banco (E5-T05a) — CALC-E5-01..08 e CALC-E5-24 — contra os golden gerados
/// executando o legado (specs/modulos/MOD-05/golden/legado/GeradorGoldenE5.cs). Igualdade exata de decimal.
/// </summary>
public class SaldoCaixaBancoParityTests
{
    private static NaturezaTipo Nat(string s) => s == "Credora" ? NaturezaTipo.Credora : NaturezaTipo.Devedora;

    private static SituacaoMovimento Sit(string s) => s == "Cancelado" ? SituacaoMovimento.Cancelado : SituacaoMovimento.Normal;

    private static string Fmt(DateTime d) => d == DateTime.MinValue ? "min" : d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    public static IEnumerable<object[]> Casos01 => Casos("CALC-E5-01-valor-calculo-saldo.csv");

    [Theory]
    [MemberData(nameof(Casos01))]
    public void CALC_E5_01_ValorCalculoSaldo(CasoE5 c)
        => Assert.Equal(Dec(c["esperado"]), SaldoCaixaBancoCalculo.ValorCalculoSaldo(Dec(c["valor"]), Dec(c["valorCarregado"])));

    public static IEnumerable<object[]> Casos02 => Casos("CALC-E5-02-valor-movto-conciliacao.csv");

    [Theory]
    [MemberData(nameof(Casos02))]
    public void CALC_E5_02_ValorMovtoConciliacao(CasoE5 c)
        => Assert.Equal(Dec(c["esperado"]), SaldoCaixaBancoCalculo.ValorMovtoConciliacao(Nat(c["natureza"]), Dec(c["valor"])));

    public static IEnumerable<object[]> Casos03 => Casos("CALC-E5-03-controle-saldo.csv");

    [Theory]
    [MemberData(nameof(Casos03))]
    public void CALC_E5_03_ControleDoSaldo(CasoE5 c)
    {
        var mov = new MovimentoFinanceiro { IdSituacao = Sit(c["situacao"]), Conciliado = Bool(c["conciliado"]), Valor = Dec(c["valor"]) };
        var controle = new ControleSaldoMovimento { ConciliadoCarregado = Bool(c["conciliadoCarregado"]), ValorCarregado = Dec(c["valorCarregado"]) };

        if (c["operacao"] == "excluir")
            SaldoCaixaBancoCalculo.ExecutarExcluirSaldo(mov, controle);
        else
            SaldoCaixaBancoCalculo.ValidarControleSaldo(mov, controle, Bool(c["persistido"]));

        Assert.Equal(Bool(c["financeiro"]), controle.ExecutarSaldoFinanceiro);
        Assert.Equal(Bool(c["conciliadoExec"]), controle.ExecutarSaldoConciliado);
        Assert.Equal(Dec(c["valorCarregadoFinal"]), controle.ValorCarregado);
        Assert.Equal(Dec(c["valorCalculoSaldo"]), SaldoCaixaBancoCalculo.ValorCalculoSaldo(mov, controle));
    }

    public static IEnumerable<object[]> Casos04Itens => Casos("CALC-E5-04-itens-saldo.csv");

    [Theory]
    [MemberData(nameof(Casos04Itens))]
    public void CALC_E5_04_ItensDoMovimento(CasoE5 c)
    {
        var mov = new MovimentoFinanceiro
        {
            IdFilial = 1,
            IdCaixaBanco = 10,
            Conciliado = Bool(c["conciliado"]),
            DataMovimento = Data(c["dataMovimento"]),
            DataConciliacao = c["dataConciliacao"] == "" ? null : Data(c["dataConciliacao"])
        };
        var controle = new ControleSaldoMovimento
        {
            ExecutarSaldoFinanceiro = Bool(c["financeiro"]),
            ExecutarSaldoConciliado = Bool(c["conciliadoExec"]),
            DataConciliacaoAnterior = c["dataConciliacaoAnterior"] == "" ? null : Data(c["dataConciliacaoAnterior"])
        };

        var itens = SaldoCaixaBancoCalculo.ObterItens(mov, controle, Bool(c["operacaoBanco"]), Bool(c["lancaConciliado"]));

        Assert.Equal(c["itens"], string.Join("|", itens.Select(i => $"{i.Tipo}@{Fmt(i.Data)}")));
        Assert.All(itens, i => Assert.StartsWith($"{(int)i.Tipo};1;10;", i.Id));
    }

    public static IEnumerable<object[]> Casos04Valores => Casos("CALC-E5-04-valores-saldo.csv", "tipoItem", "index");

    [Theory]
    [MemberData(nameof(Casos04Valores))]
    public void CALC_E5_04_ValoresDoItem(CasoE5 c)
        => IguaisColunas(Colunas(c["esperado"]),
            SaldoCaixaBancoCalculo.CalcularValores(Enum.Parse<SaldoCaixaTipo>(c["tipoItem"]), Movimento(c), int.Parse(c["index"])));

    public static IEnumerable<object[]> Casos05 => Casos("CALC-E5-05-saldos-posteriores.csv", "tipoItem", "index");

    [Theory]
    [MemberData(nameof(Casos05))]
    public void CALC_E5_05_SaldosDasDatasPosteriores(CasoE5 c)
        => IguaisColunas(Colunas(c["esperado"]),
            SaldoCaixaBancoCalculo.CalcularSaldos(Enum.Parse<SaldoCaixaTipo>(c["tipoItem"]), Movimento(c), int.Parse(c["index"])));

    private static MovimentoSaldo Movimento(CasoE5 c) => new(Nat(c["natureza"]), Sit(c["situacao"]), Bool(c["conciliado"]),
        SaldoCaixaBancoCalculo.ValorCalculoSaldo(Dec(c["valor"]), Dec(c["valorCarregado"])), Bool(c["cheque"]));

    public static IEnumerable<object[]> Casos06 => Casos("CALC-E5-06-linha-nova.csv");

    [Theory]
    [MemberData(nameof(Casos06))]
    public void CALC_E5_06_LinhaNovaDoSaldoDiario(CasoE5 c)
    {
        var item = new ItemSaldoCaixa(SaldoCaixaTipo.SaldoCaixa, 1, 10, new DateTime(2026, 3, 10));
        SaldoCaixaBanco? anterior = Bool(c["temAnterior"])
            ? new SaldoCaixaBanco
            {
                SaldoAnterior = Dec(c["saldoAnterior"]),
                TotalCredito = Dec(c["totalCredito"]),
                TotalDebito = Dec(c["totalDebito"]),
                SaldoAnteriorConciliado = Dec(c["saldoAnteriorConciliado"]),
                TotalCreditoConciliado = Dec(c["totalCreditoConciliado"]),
                TotalDebitoConciliado = Dec(c["totalDebitoConciliado"])
            }
            : null;

        var linha = SaldoCaixaBancoCalculo.NovaLinha(item, anterior);

        Assert.Equal(Dec(c["novoSaldoAnterior"]), linha.SaldoAnterior);
        Assert.Equal(Dec(c["novoSaldoAnteriorConciliado"]), linha.SaldoAnteriorConciliado);
        Assert.Equal((10, 1, new DateTime(2026, 3, 10)), (linha.IdCaixaBanco, linha.IdFilial, linha.DataSaldo));
        Assert.Equal(new decimal?[] { 0m, 0m, 0m, 0m },
            new[] { linha.TotalCredito, linha.TotalDebito, linha.TotalCreditoConciliado, linha.TotalDebitoConciliado });
        Assert.False(linha.Conferido);
    }

    public static IEnumerable<object[]> Casos07 => Casos("CALC-E5-07-acumulacao.csv");

    [Theory]
    [MemberData(nameof(Casos07))]
    public void CALC_E5_07_AcumulacaoNaTransacao(CasoE5 c)
    {
        var item = new ItemSaldoCaixa(SaldoCaixaTipo.Caixa, 1, 10, new DateTime(2026, 3, 10));
        var acumulador = new AcumuladorSaldoCaixa();
        foreach (var parcela in c["parcelas"].Split('/'))
            acumulador.Adicionar(item with { }, Colunas(parcela), null);

        var obtido = Assert.Single(acumulador.Itens).Valores;
        IguaisColunas(Colunas(c["esperado"]), obtido);

        // DÚVIDA-E5-4: o legado manda o valor ao SQL como texto (double.ToString, às vezes "1E-05"); o novo manda o decimal
        // por parâmetro. O texto do legado, lido como número, é o mesmo valor.
        foreach (Match m in Regex.Matches(c["sqlSet"], @"(\w+) = \1 (\+ |\s)(\S+?)(,|$)"))
            Assert.Equal(decimal.Parse(m.Groups[3].Value, NumberStyles.Float, CultureInfo.InvariantCulture), obtido[m.Groups[1].Value]);
        Assert.Equal(obtido.Count, Regex.Matches(c["sqlSet"], " = ").Count);
    }

    public static IEnumerable<object[]> Casos08 => Casos("CALC-E5-08-recalculo.csv");

    [Theory]
    [MemberData(nameof(Casos08))]
    public void CALC_E5_08_RecalculoDoSaldoFinanceiro(CasoE5 c)
    {
        var linhas = Itens(c["linhas"]).Select(f => new LinhaMovimentoRecalculo(int.Parse(f[0]), Data(f[1]), (NaturezaTipo)int.Parse(f[2]),
            f[3] == "1", (ContaTipo)int.Parse(f[4]), Dec(f[5]))).ToList();
        var persistidos = Itens(c["persistidos"]).Select(f => new SaldoPersistidoRecalculo(int.Parse(f[0]), (ContaTipo)int.Parse(f[1]),
            Dec(f[2]), Dec(f[3]), Dec(f[4]), Dec(f[5]))).ToList();
        var cheques = Itens(c["cheques"]).ToDictionary(f => int.Parse(f[0]), f => f[1]);

        var passos = RecalculoSaldoFinanceiroCalculo.Calcular(linhas, persistidos, idFilial: 1);

        var esperado = c["saida"].Split('|').Select(p => p.Split(':')).ToList();
        Assert.Equal(esperado.Count, passos.Count);
        for (int i = 0; i < passos.Count; i++)
        {
            var e = esperado[i];
            switch (passos[i])
            {
                case InserirSaldoCaixaBanco ins:
                    var l = ins.Linha;
                    Assert.Equal("L", e[0]);
                    Assert.Equal((int.Parse(e[1]), Data(e[2]), 1), (l.IdCaixaBanco, l.DataSaldo, l.IdFilial));
                    Assert.Equal(new decimal?[] { Dec(e[3]), Dec(e[4]), Dec(e[5]), Dec(e[6]), Dec(e[7]), Dec(e[8]) },
                        new[] { l.SaldoAnterior, l.TotalCredito, l.TotalDebito, l.SaldoAnteriorConciliado, l.TotalCreditoConciliado, l.TotalDebitoConciliado });
                    Assert.False(l.Conferido);
                    break;
                case AtualizarCaixaBanco u:
                    Assert.Equal("U", e[0]);
                    Assert.Equal((int.Parse(e[1]), (ContaTipo)int.Parse(e[2]), Dec(e[3])), (u.IdCaixaBanco, u.TipoConta, u.Saldo));
                    if (u.TipoConta == ContaTipo.Caixa)
                    {
                        Assert.Equal(4, e.Length);
                        break;
                    }
                    Assert.Equal((Dec(e[4]), Dec(e[5])), (u.CreditoPendente, u.DebitoPendente));
                    // o cheque pendente é um SQL próprio (E5-T06): no gerador vem do parâmetro do caso
                    Assert.Equal(Dec(cheques.GetValueOrDefault(u.IdCaixaBanco, "0")), Dec(e[6]));
                    break;
                default:
                    Assert.Fail("passo desconhecido");
                    break;
            }
        }
    }

    private static IEnumerable<string[]> Itens(string texto) => texto == "" ? [] : texto.Split('|').Select(l => l.Split(':'));

    public static IEnumerable<object[]> Casos24 => Casos("CALC-E5-24-total-conciliacao.csv");

    [Theory]
    [MemberData(nameof(Casos24))]
    public void CALC_E5_24_TotaisDaConciliacao(CasoE5 c)
    {
        var linhas = Itens(c["linhas"]).Select(f =>
            (f[2] == "1", SaldoCaixaBancoCalculo.ValorMovtoConciliacao(f[1] == "Credora" ? NaturezaTipo.Credora : NaturezaTipo.Devedora, Dec(f[0]))));

        var total = SaldoCaixaBancoCalculo.CalcularTotalConciliacao(Dec(c["saldoAnterior"]), linhas);

        Assert.Equal(new TotalConciliacao(Dec(c["saldoAnteriorFinal"]), int.Parse(c["qtde"]), Dec(c["total"]), Dec(c["novoSaldo"])), total);
    }
}
