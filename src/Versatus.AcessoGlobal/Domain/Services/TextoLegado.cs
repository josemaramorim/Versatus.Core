using System.Text;
using System.Text.RegularExpressions;

namespace Versatus.AcessoGlobal.Domain.Services;

/// <summary>
/// Funções de texto do legado usadas pelas regras dos cadastros, transcritas sem corrigir (Regra 5):
/// geral/Funcoes.cs — LimparTexto (892-925), ReplaceTexto (938-1006), ReplaceClearString (1019-1030),
/// ValidarStringNumerica (1161-1195) e ValidarStringLetra (1248-1282). O arquivo do legado é Windows-1252: os
/// caracteres 0x93, 0x94, 0x96 e 0x99 são “ ” – ™. Spec docs/spec_cadastro_dinamico.md §4.
/// </summary>
public static class TextoLegado
{
    private const string Invalidos = "ÁÉÍÓÚáéíóúÀÈÌÒÙàèìòùÃÕÑãõñçÇÂÊÎÔÛâêîôûÄËÏÖÜäëïöüºª";
    private const string Validos = "AEIOUaeiouAEIOUaeiouAONaoncCAEIOUaeiouAEIOUaeiouoa";

    // ReplaceTexto:944-972, na ordem do legado
    private static readonly string[] Retirados =
    {
        "¦", "|", "/", "'", "^", "~", "´", "`", "¨", "°", "*", "\u201C", "\u201D", @"\", "\u2013", "§", "«", "¬", "©",
        "®", "¯", "°", "±", "¹", "²", "³", "»", "\u2122", "\u001F",
    };

    // ReplaceTexto:977 — a expressão do legado, igual (o colchete fecha a classe antes do fim: ela só troca um
    // caractere fora da lista seguido de um ou mais ']').
    private static readonly Regex ForaDaLista = new("[^a-zA-Z0-9-.,$@#$%&*()+<>?{}[]]+", RegexOptions.Compiled);

    public static string LimparTexto(string? texto)
    {
        if (string.IsNullOrEmpty(texto))
            return "";

        var r = new StringBuilder();
        foreach (var c in texto)
        {
            if (c == 10)
                continue;

            var i = Invalidos.IndexOf(c);
            if (i < 0)
            {
                r.Append(c == 13 || c == 9 ? ' ' : c);
                continue;
            }

            r.Append(Validos[i]);
        }

        return r.ToString();
    }

    public static string? ReplaceTexto(string? s, bool limparTraco, bool limparPonto, bool limparVirgula)
    {
        if (string.IsNullOrEmpty(s))
            return s;

        foreach (var x in Retirados)
            s = s.Replace(x, "");

        s = ForaDaLista.Replace(s, " ");

        if (limparPonto)
            s = s.Replace(".", "");
        if (limparTraco)
            s = s.Replace("-", "");
        if (limparVirgula)
            s = s.Replace(",", "");

        s = s.Trim();
        s = s.Replace("?", "}>+<{");

        // Encoding.Convert(Unicode → ASCII): o que não é ASCII vira '?'
        var ascii = new StringBuilder(s.Length);
        foreach (var c in s)
            ascii.Append(c <= 0x7F ? c : '?');
        s = ascii.ToString();

        s = s.Replace("?", "");
        s = s.Replace("}>+<{", "?");
        return s;
    }

    public static string ReplaceClearString(string? str, bool limparTraco, bool limparPonto, bool limparVirgula)
    {
        if (string.IsNullOrEmpty(str))
            return "";

        str = LimparTexto(str);
        str = str.Trim();
        str = ReplaceTexto(str, limparTraco, limparPonto, limparVirgula) ?? "";
        return str.Trim();
    }

    /// <summary>Vazio é válido; ignora espaços.</summary>
    public static bool ValidarStringNumerica(string? s)
    {
        if (string.IsNullOrEmpty(s))
            return true;

        s = s.Trim().Replace(" ", "").Trim();
        foreach (var c in s)
            if (!char.IsNumber(c))
                return false;
        return true;
    }

    /// <summary>Vazio é válido; ignora espaços.</summary>
    public static bool ValidarStringLetra(string? s)
    {
        if (string.IsNullOrEmpty(s))
            return true;

        s = s.Trim().Replace(" ", "").Trim();
        foreach (var c in s)
            if (!char.IsLetter(c))
                return false;
        return true;
    }
}
