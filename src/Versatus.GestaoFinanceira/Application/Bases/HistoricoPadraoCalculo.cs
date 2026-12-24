using System.Globalization;
using System.Text.RegularExpressions;
using Versatus.GestaoFinanceira.Application.Ports;

namespace Versatus.GestaoFinanceira.Application.Bases;

// Origem: acesso.global/HistoricoPadrao.cs (GerarHistorico:364-393, regraHistoricoPattern:33, GetCleanProp:132-135,
// GetHistoricoEntidade:416-423) + gestao.financeira/DocumentoFinanceiroBase.cs (HistoricoPropriedades:1256-1259,
// HistoricoValor:1264-1291) + acesso.global/Entidade.cs (GetInfoEntidade:2371-2420) + geral/Funcoes.cs
// (Formatar:747-759, FormatarValor:93-96 com MascaraValor "###,###,###,##0.00", FormatarData:189-192).
// Cobre (E4-T07a1): OP-E4-01 (passo "Historico = HistoricoPadrao.GerarHistorico(historico, this)").
//
// Transcrito sem refatorar (Regra 5). O texto do histórico do documento é o texto padrão da operação
// (AplicarOperacao, E4-T07a2) ou o digitado; ao gravar, cada {Propriedade} é trocada pelo valor do documento.
public static class HistoricoPadraoCalculo
{
    /// <summary>HistoricoPadrao.regraHistoricoPattern.</summary>
    public const string RegraHistoricoPattern = @"{([^}]+)}";

    /// <summary>DocumentoFinanceiroBase.HistoricoPropriedades — a posição define o valor (HistoricoValor).</summary>
    public static readonly string[] PropriedadesDocumento =
        ["Entidade", "EntidadeRazao", "EntidadeNomeRazao", "TipoDocumento", "Numero", "DataEmissao", "ValorTotal"];

    /// <summary>DocumentoFinanceiroBase.HistoricoValor: propriedade desconhecida → "(n/d)".</summary>
    public const string NaoDefinido = "(n/d)";

    private static readonly CultureInfo PtBr = CultureInfo.GetCultureInfo("pt-BR");

    /// <summary>
    /// HistoricoPadrao.GerarHistorico: troca cada {Propriedade} do texto pelo valor formatado. Texto vazio → "".
    /// </summary>
    public static string GerarHistorico(string? textoPadrao, Func<string, object?> historicoValor)
    {
        ArgumentNullException.ThrowIfNull(historicoValor);

        if (string.IsNullOrEmpty(textoPadrao))
            return "";

        Regex re = new Regex(RegraHistoricoPattern, RegexOptions.IgnoreCase | RegexOptions.Multiline);
        Match m = re.Match(textoPadrao);
        string r = "";
        int last = -1;

        while (m.Success)
        {
            if (m.Index > (last + 1))
                r += textoPadrao.Substring(last + 1, (m.Index - last - 1));

            object? value = historicoValor(GetCleanProp(m.Value));
            if (value == null)
                value = "";

            r += Formatar(value);
            last = m.Index + m.Length - 1;

            m = m.NextMatch();
        }

        if ((last + 1) < textoPadrao.Length)
            r += textoPadrao.Substring(last + 1);

        return r;
    }

    /// <summary>Dados do documento que o HistoricoValor do legado expõe.</summary>
    public sealed record DadosHistoricoDocumento(int IdEntidade, EntidadeHistoricoInfo? Entidade, string? DescricaoTipoDocumento,
        string? NumeroDocumento, DateTime DataEmissao, decimal Valor);

    /// <summary>DocumentoFinanceiroBase.HistoricoValor (comparação sem diferenciar maiúsculas — MatrizIndexOf(…, true)).</summary>
    public static object? HistoricoValorDocumento(string propriedade, DadosHistoricoDocumento dados)
    {
        ArgumentNullException.ThrowIfNull(dados);

        int idx = Array.FindIndex(PropriedadesDocumento, p => string.Equals(p, propriedade, StringComparison.OrdinalIgnoreCase));

        if (idx == 0 || idx == 1 || idx == 2)
        {
            TipoInfoEntidade tipo = TipoInfoEntidade.SomenteNome;
            if (idx != 0)
                tipo = (idx == 1) ? TipoInfoEntidade.Nome : TipoInfoEntidade.NomeRazao;

            return GetHistoricoEntidade(tipo, dados.IdEntidade, dados.Entidade);
        }

        if (idx == 3)
            return dados.DescricaoTipoDocumento ?? "";

        if (idx == 4)
            return dados.NumeroDocumento;

        if (idx == 5)
            return dados.DataEmissao;

        if (idx == 6)
            return (double)dados.Valor;

        return NaoDefinido;
    }

    /// <summary>Entidade.TipoInfoEntidade (só os tipos que o histórico usa).</summary>
    public enum TipoInfoEntidade
    {
        SomenteNome,
        Nome,
        NomeRazao,
    }

    /// <summary>HistoricoPadrao.GetHistoricoEntidade: "{id} - {info}"; sem entidade → "".</summary>
    public static string GetHistoricoEntidade(TipoInfoEntidade tipo, int idEntidade, EntidadeHistoricoInfo? e)
    {
        if (e == null)
            return "";

        string s = GetInfoEntidade(tipo, e);
        return String.Format("{0} - {1}", idEntidade, s);
    }

    /// <summary>Entidade.GetInfoEntidade para SomenteNome / Nome / NomeRazao.</summary>
    public static string GetInfoEntidade(TipoInfoEntidade tipo, EntidadeHistoricoInfo e)
    {
        ArgumentNullException.ThrowIfNull(e);

        string nome = e.Nome;
        if (tipo == TipoInfoEntidade.SomenteNome)
            return nome;

        string? razao = null;

        if (e.Juridica || e.FisicaTipoJuridica)
        {
            if (tipo == TipoInfoEntidade.Nome)
                nome = (!String.IsNullOrEmpty(e.RazaoSocial)) ? e.RazaoSocial : nome;

            if (tipo == TipoInfoEntidade.NomeRazao)
            {
                razao = (!String.IsNullOrEmpty(e.RazaoSocial)) ? e.RazaoSocial : null;
                if (!String.IsNullOrEmpty(razao) && nome.Equals(razao))
                    razao = null;
            }
        }

        if (tipo == TipoInfoEntidade.Nome)
            return nome;

        if (String.IsNullOrEmpty(razao))
            return nome;

        return String.Format("{0} ({1})", nome, razao);
    }

    /// <summary>HistoricoPadrao.GetCleanProp: tira as chaves.</summary>
    private static string GetCleanProp(string p) => p.Substring(1, p.Length - 2);

    /// <summary>Funcoes.Formatar(value, value.GetType()) na cultura pt-BR (bool não ocorre no documento).</summary>
    private static string Formatar(object value)
    {
        if (value is double d)
            return String.Format(PtBr, "{0:###,###,###,##0.00}", d);

        if (value is DateTime data)
            return String.Format(PtBr, "{0:" + PtBr.DateTimeFormat.ShortDatePattern + "}", data);

        return value.ToString() ?? "";
    }
}
