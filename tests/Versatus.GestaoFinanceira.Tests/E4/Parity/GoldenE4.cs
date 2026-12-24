using System.Globalization;
using Versatus.GestaoFinanceira.Application.Bases;

namespace Versatus.GestaoFinanceira.Tests.E4.Parity;

/// <summary>
/// Leitura dos golden values do E4 (E4/golden/*.csv), gerados executando o código legado em .NET
/// Framework 4 — specs/modulos/MOD-05/golden/legado/GeradorGoldenE4.cs (coluna origem=legado).
/// Listas dentro de um campo vêm separadas por "|"; os campos de um item, por ":".
/// </summary>
internal static class GoldenE4
{
    public static IEnumerable<Dictionary<string, string>> Ler(string arquivo)
    {
        var linhas = File.ReadAllLines(Path.Combine(AppContext.BaseDirectory, "E4", "golden", arquivo));
        var cabecalho = linhas[0].Split(';');
        foreach (var linha in linhas.Skip(1).Where(l => !string.IsNullOrWhiteSpace(l)))
        {
            var campos = linha.Split(';');
            yield return cabecalho.Select((h, i) => (h, v: i < campos.Length ? campos[i] : ""))
                .ToDictionary(p => p.h, p => p.v);
        }
    }

    /// <summary>Cada caso vira uma linha do Theory, com o dicionário inteiro (mantém os testes curtos).</summary>
    public static IEnumerable<object[]> Casos(string arquivo) =>
        Ler(arquivo).Select(c => new object[] { c["caso"], new Caso(c) });

    public static decimal Dec(string texto) => decimal.Parse(texto, NumberStyles.Float, CultureInfo.InvariantCulture);

    public static DateTime Data(string texto) => DateTime.ParseExact(texto, "yyyy-MM-dd", CultureInfo.InvariantCulture);

    public static bool Bool(string texto) => texto == "true";

    public static List<decimal> Lista(string texto) =>
        texto == "" ? new List<decimal>() : texto.Split('|').Select(Dec).ToList();

    /// <summary>Itens "valorCalculado:valorConvertido:desconto:credora:comissao" separados por "|".</summary>
    public static List<CalculadoraItemFinanceiro.ItemMovimento> ItensMovimento(string texto) =>
        texto == ""
            ? new List<CalculadoraItemFinanceiro.ItemMovimento>()
            : texto.Split('|').Select(i => i.Split(':')).Select(f =>
                new CalculadoraItemFinanceiro.ItemMovimento(Dec(f[0]), Dec(f[1]), f[2] == "1", f[3] == "1", f[4] == "1"))
              .ToList();

    /// <summary>
    /// Feriados usados pelo gerador (os mesmos do GeradorGoldenE3 — GLOFERIADO do banco de dev, mais
    /// 2026-02-17 por data). DiaUtil igual ao do ConversorIndiceService (Feriado.DiaUtil:426-432).
    /// </summary>
    public static bool DiaUtil(DateTime d) => ConversorIndiceService.DiaUtil(d, Feriado(d));

    /// <summary>VerificarDataFeriado do legado: só o feriado (fixo por dia/mês ou por data), sem o fim de semana.</summary>
    public static bool Feriado(DateTime d)
    {
        string[] diaMes = { "01/01", "21/04", "01/05", "07/09", "12/10", "02/11", "15/11", "25/12" };
        return diaMes.Contains(d.ToString("dd/MM", CultureInfo.InvariantCulture)) || d.Date == new DateTime(2026, 2, 17);
    }
}

/// <summary>Linha do golden; o ToString mostra o nome do caso na saída do teste.</summary>
public sealed class Caso(Dictionary<string, string> campos)
{
    public string this[string coluna] => campos[coluna];

    public override string ToString() => campos["caso"];
}
