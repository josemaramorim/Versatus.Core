using System.Globalization;
using Versatus.SharedKernel.Enums;

namespace Versatus.GestaoFinanceira.Tests.E2;

/// <summary>
/// Leitura dos golden values do E2 (E2/golden/*.csv), gerados executando o código legado em .NET
/// Framework 4 — specs/modulos/MOD-05/golden/legado/GeradorGoldenE2.cs (coluna origem=legado).
/// </summary>
internal static class GoldenE2
{
    public static IEnumerable<Dictionary<string, string>> Ler(string arquivo)
    {
        var linhas = File.ReadAllLines(Path.Combine(AppContext.BaseDirectory, "E2", "golden", arquivo));
        var cabecalho = linhas[0].Split(';');
        foreach (var linha in linhas.Skip(1).Where(l => !string.IsNullOrWhiteSpace(l)))
        {
            var campos = linha.Split(';');
            yield return cabecalho.Select((h, i) => (h, v: i < campos.Length ? campos[i] : ""))
                .GroupBy(p => p.h).ToDictionary(g => g.Key, g => g.First().v);
        }
    }

    public static decimal Dec(string texto) => decimal.Parse(texto, NumberStyles.Float, CultureInfo.InvariantCulture);

    /// <summary>Lista "a:b:c|d:e:f" → linhas de campos.</summary>
    public static IReadOnlyList<string[]> Lista(string texto)
        => string.IsNullOrEmpty(texto) ? [] : [.. texto.Split('|').Select(item => item.Split(':'))];

    public static FormaPagtoTipo Forma(string texto) => (FormaPagtoTipo)int.Parse(texto, CultureInfo.InvariantCulture);
}
