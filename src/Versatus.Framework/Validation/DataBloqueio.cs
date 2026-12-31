using System.Globalization;

namespace Versatus.Framework.Validation;

// Origem: servidor/servidor.factory/AcessoGlobalFactory.cs:1372-1412 (ValidarDataBloqueio +
// GetDiasBloqueioDocumento). Regra pura: a data do sistema e o parâmetro DiasBloqueioDocumentos
// chegam por argumento (o adapter da IDataBloqueioPorta lê o parâmetro).
// Cobre: VAL-E4-01, VAL-E4-28, VAL-E4-29 (texto devolvido ao documento e às parcelas) e VAL-SPC-02
// (Cliente SPC, MOD-02). No Framework para o Acesso Global e a Gestão Financeira usarem a mesma regra (CL4-D4).
public static class DataBloqueio
{
    public const string NomeParametro = "DiasBloqueioDocumentos";

    public const string MsgDataMinima = "A data {0} informada '{1}' deve ser superior a data mínima ({2}).";
    public const string MsgDiasExcedidos = "O número de dias configurado para bloqueio, deve ser inferior a 7.300 dias.";
    public const string MsgDataBloqueio = "A data {0} informada '{1}' deve ser superior a data configurada para bloqueio ({2}).";

    private static readonly CultureInfo PtBr = CultureInfo.GetCultureInfo("pt-BR");

    /// <param name="rotulo">"emissão", "vencimento", "cobrança" ou "movimento".</param>
    /// <param name="dataSistema">AmbienteServidorGlobal.DataSistema.</param>
    /// <param name="diasParametro">Valor do parâmetro; ≤ 0 (ou ausente) vale 365.</param>
    /// <returns>A mensagem do legado, ou null quando a data é aceita.</returns>
    public static string? Validar(string rotulo, DateTime data, DateTime dataSistema, int diasParametro)
    {
        var dataMinima = dataSistema.AddYears(-214);
        if (data < dataMinima)
            return string.Format(PtBr, MsgDataMinima, rotulo, Curta(data), Curta(dataMinima));

        if (diasParametro > 7300)
            return MsgDiasExcedidos;

        var dias = diasParametro > 0 ? diasParametro : 365;
        var dataLimite = dataSistema.AddDays(-dias);
        return data < dataLimite
            ? string.Format(PtBr, MsgDataBloqueio, rotulo, Curta(data), Curta(dataLimite))
            : null;
    }

    private static string Curta(DateTime data) => data.ToString("d", PtBr);
}
