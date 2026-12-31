using System.Text.Json;
using System.Text.RegularExpressions;
using FluentAssertions;
using Xunit;

namespace Versatus.AcessoGlobal.Tests;

/// <summary>
/// Regra 21 — nenhum parâmetro do legado pode ser esquecido na conversão.
/// Confere specs/parametros/inventario.json (parâmetros lidos pelos arquivos já migrados) contra
/// specs/parametros/matriz-parametros.md. Roda no CI. Quando o snapshot projeto_tag_1906/ existe
/// (máquina de desenvolvimento), também reextrai do legado e reprova inventário desatualizado.
/// </summary>
public class ParametrosConferidosTests
{
    /// <summary>
    /// Teto de lacunas. Só pode descer: quem fecha uma lacuna (status coberto, com testes) baixa este
    /// número no mesmo commit. Subir exige registrar o motivo no RV e passa pela revisão do usuário.
    /// </summary>
    private const int LacunasTeto = 44;

    private static readonly string Raiz = AcharRaiz();

    private static string AcharRaiz()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "CLAUDE.md"))) dir = dir.Parent;
        return dir?.FullName ?? throw new InvalidOperationException("Raiz do repositório (CLAUDE.md) não encontrada.");
    }

    private sealed record Linha(string Par, string Constante, string Status, string Testes, string Rv);

    private static Dictionary<string, (string Chave, List<string> Leituras)> Inventario()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(Raiz, "specs", "parametros", "inventario.json")));
        return doc.RootElement.EnumerateObject().ToDictionary(
            p => p.Name,
            p => (p.Value.GetProperty("chave").GetString()!,
                  p.Value.GetProperty("leituras").EnumerateArray().Select(x => x.GetString()!).ToList()));
    }

    private static List<Linha> Matriz()
    {
        var linhas = new List<Linha>();
        foreach (var l in File.ReadAllLines(Path.Combine(Raiz, "specs", "parametros", "matriz-parametros.md")))
        {
            if (!l.StartsWith("| PAR-")) continue;
            var c = l.Split('|').Select(x => x.Trim()).ToArray();
            // | PAR | Constante | Chave | Tipo | Nível | Valores | Valor dev | Leituras | Status | Testes | RV |
            linhas.Add(new Linha(c[1], c[2].Trim('`'), c[9], c[10], c[11]));
        }
        return linhas;
    }

    [Fact]
    public void Todo_parametro_do_inventario_tem_uma_linha_na_matriz()
    {
        var inv = Inventario();
        var matriz = Matriz();
        matriz.Select(l => l.Constante).Should().OnlyHaveUniqueItems("cada parâmetro tem uma linha só");
        inv.Keys.Except(matriz.Select(l => l.Constante)).Should().BeEmpty("todo parâmetro lido pelo legado migrado precisa de linha PAR");
        matriz.Select(l => l.Constante).Except(inv.Keys).Should().BeEmpty("linha PAR sem parâmetro no inventário");
    }

    [Fact]
    public void Status_so_pode_ser_coberto_ou_lacuna()
    {
        Matriz().Where(l => l.Status is not ("coberto" or "lacuna")).Select(l => l.Par).Should().BeEmpty();
    }

    [Fact]
    public void Linha_coberta_cita_testes_que_existem()
    {
        var cs = Directory.GetFiles(Path.Combine(Raiz, "tests"), "*.cs", SearchOption.AllDirectories)
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}"))
            .ToDictionary(f => f, File.ReadAllText);
        var front = Directory.GetFiles(Path.Combine(Raiz, "src", "Versatus.Frontend", "src"), "*.test.ts*", SearchOption.AllDirectories)
            .Select(Path.GetFileName).ToHashSet();

        var faltando = new List<string>();
        foreach (var l in Matriz().Where(l => l.Status == "coberto"))
        {
            var testes = l.Testes.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
            if (testes.Length == 0 || l.Testes == "—") { faltando.Add($"{l.Par}: coberto sem teste"); continue; }
            foreach (var t in testes)
            {
                if (t.EndsWith(".test.ts") || t.EndsWith(".test.tsx"))
                {
                    if (!front.Contains(t)) faltando.Add($"{l.Par}: {t}");
                    continue;
                }
                var partes = t.Split('.');
                var ok = partes.Length == 2 && cs.Values.Any(txt =>
                    Regex.IsMatch(txt, $@"\bclass {Regex.Escape(partes[0])}\b") &&
                    Regex.IsMatch(txt, $@"\b{Regex.Escape(partes[1])}\s*\("));
                if (!ok) faltando.Add($"{l.Par}: {t}");
            }
        }
        faltando.Should().BeEmpty("linha coberta precisa citar testes existentes (Classe.Metodo ou arquivo .test.ts)");
    }

    [Fact]
    public void Linha_com_lacuna_aponta_um_RV_existente()
    {
        var tasks = File.ReadAllText(Path.Combine(Raiz, "specs", "modulos", "MOD-05", "tasks.md"));
        Matriz().Where(l => l.Status == "lacuna" && !Regex.IsMatch(tasks, $@"^\| {Regex.Escape(l.Rv)} \|", RegexOptions.Multiline))
            .Select(l => $"{l.Par} -> {l.Rv}").Should().BeEmpty();
    }

    [Fact]
    public void Total_de_lacunas_bate_com_o_teto()
    {
        var lacunas = Matriz().Count(l => l.Status == "lacuna");
        lacunas.Should().Be(LacunasTeto,
            "fechou lacuna: baixe LacunasTeto; apareceu lacuna nova: registre no RV e peça a revisão do usuário");
    }

    [Fact]
    public void Inventario_esta_atualizado_com_o_legado_quando_o_snapshot_existe()
    {
        var legado = Path.Combine(Raiz, "projeto_tag_1906");
        var parametroCs = Path.Combine(legado, "geral", "Parametro.cs");
        if (!File.Exists(parametroCs)) return; // CI: o snapshot não é versionado; confere o inventário commitado.

        var latin1 = System.Text.Encoding.Latin1;
        var padrao = new Regex(@"Parametros\.(\w+)");
        var esperado = new SortedDictionary<string, List<string>>(StringComparer.Ordinal);
        foreach (var entrada in File.ReadAllLines(Path.Combine(Raiz, "specs", "parametros", "manifesto-legado.txt"))
                     .Select(x => x.Trim()).Where(x => x.Length > 0 && !x.StartsWith('#')))
        {
            // "arquivo|inicio-fim": só o trecho migrado de um arquivo grande (como no extrair.py).
            var partes = entrada.Split('|');
            var rel = partes[0].Trim();
            var (inicio, fim) = partes.Length > 1
                ? (int.Parse(partes[1].Split('-')[0]), int.Parse(partes[1].Split('-')[1]))
                : (1, int.MaxValue);
            var caminho = Path.Combine(legado, rel.Replace('/', Path.DirectorySeparatorChar));
            File.Exists(caminho).Should().BeTrue($"arquivo do manifesto inexistente: {rel}");
            var linhas = File.ReadAllText(caminho, latin1).Split('\n');
            for (var i = 0; i < linhas.Length; i++)
                if (i + 1 >= inicio && i + 1 <= fim)
                foreach (Match m in padrao.Matches(linhas[i]))
                {
                    if (!esperado.TryGetValue(m.Groups[1].Value, out var lista)) esperado[m.Groups[1].Value] = lista = new();
                    lista.Add($"{rel}:{i + 1}");
                }
        }
        var inv = Inventario();
        inv.Keys.Should().BeEquivalentTo(esperado.Keys, "rode python -I scripts/parametros/extrair.py");
        foreach (var (k, leituras) in esperado)
            inv[k].Leituras.Should().BeEquivalentTo(leituras, $"leituras de {k} mudaram: rode scripts/parametros/extrair.py");
    }
}
