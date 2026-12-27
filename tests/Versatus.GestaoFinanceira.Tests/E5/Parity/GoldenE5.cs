using System.Globalization;

namespace Versatus.GestaoFinanceira.Tests.E5.Parity;

/// <summary>
/// Leitura dos golden values do E5 (E5/golden/*.csv), gerados executando o código legado em .NET
/// Framework 4 — specs/modulos/MOD-05/golden/legado/GeradorGoldenE5.cs (coluna origem=legado).
/// Listas dentro de um campo vêm separadas por "|"; os campos de um item, por ":"; colunas por "CHAVE=valor".
/// </summary>
internal static class GoldenE5
{
    public static IEnumerable<Dictionary<string, string>> Ler(string arquivo)
    {
        var linhas = File.ReadAllLines(Path.Combine(AppContext.BaseDirectory, "E5", "golden", arquivo));
        var cabecalho = linhas[0].Split(';');
        foreach (var linha in linhas.Skip(1).Where(l => !string.IsNullOrWhiteSpace(l)))
        {
            var campos = linha.Split(';');
            yield return cabecalho.Select((h, i) => (h, v: i < campos.Length ? campos[i] : ""))
                .ToDictionary(p => p.h, p => p.v);
        }
    }

    /// <summary>Cada caso vira uma linha do Theory; o nome junta as colunas de identificação para ficar único.</summary>
    public static IEnumerable<object[]> Casos(string arquivo, params string[] chaves) =>
        Ler(arquivo).Select(c => new object[] { new CasoE5(c, chaves) });

    public static decimal Dec(string texto) => decimal.Parse(texto, NumberStyles.Float, CultureInfo.InvariantCulture);

    public static DateTime Data(string texto) => DateTime.ParseExact(texto, "yyyy-MM-dd", CultureInfo.InvariantCulture);

    public static bool Bool(string texto) => texto == "true";

    /// <summary>"CHAVE=valor|CHAVE=valor" → dicionário; "null" → null.</summary>
    public static Dictionary<string, decimal>? Colunas(string texto)
    {
        if (texto == "null")
            return null;
        if (texto == "")
            return new Dictionary<string, decimal>();
        return texto.Split('|').Select(p => p.Split('=')).ToDictionary(kv => kv[0], kv => Dec(kv[1]));
    }

    /// <summary>Compara dois conjuntos de colunas com igualdade exata de decimal.</summary>
    public static void IguaisColunas(IReadOnlyDictionary<string, decimal>? esperado, IReadOnlyDictionary<string, decimal>? obtido)
    {
        if (esperado is null)
        {
            Assert.Null(obtido);
            return;
        }

        Assert.NotNull(obtido);
        Assert.Equal(esperado.Keys.OrderBy(k => k, StringComparer.Ordinal), obtido!.Keys.OrderBy(k => k, StringComparer.Ordinal));
        foreach (var (k, v) in esperado)
            Assert.Equal(v, obtido[k]);
    }
}

/// <summary>Linha do golden; o ToString mostra o caso (e as colunas de identificação) na saída do teste.</summary>
public sealed class CasoE5(Dictionary<string, string> campos, string[] chaves)
{
    public string this[string coluna] => campos[coluna];

    public override string ToString() =>
        chaves.Length == 0 ? campos["caso"] : campos["caso"] + "/" + string.Join("/", chaves.Select(k => campos[k]));
}
