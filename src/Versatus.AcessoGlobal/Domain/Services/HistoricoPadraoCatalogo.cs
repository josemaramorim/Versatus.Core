using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Versatus.AcessoGlobal.Domain.Services;

/// <summary>
/// Campos ("marcações") aceitos no texto do histórico padrão, por processo (HP-B1, spec §6.1).
/// O legado descobre em tempo de execução as classes <c>IObjetoHistorico</c>
/// (servidor.factory/AcessoGlobalFactory.cs, ObjetoHistorico:93-105, GetHistoricoProp:1604-1614):
/// a chave é o <c>HistoricoProcesso()</c> de cada classe e a lista é o <c>HistoricoPropriedades()</c> dela.
/// Aqui a tabela é estática, transcrita de cada classe sem mudar nome nem ordem (as chaves já estão gravadas
/// nos textos dos clientes, inclusive "Datamovimento", "Numerodocumento" e "Tipomovimento").
/// As chaves são os números do GLOTIPOENUMERADO pai 129, conferidos no banco (Regra 19).
/// </summary>
public static class HistoricoPadraoCatalogo
{
    /// <summary>acesso.global/HistoricoPadrao.cs:33 (regraHistoricoPattern).</summary>
    public const string RegraHistoricoPattern = @"{([^}]+)}";

    /// <summary>gestao.financeira/DocumentoFinanceiroBase.cs:1256 — Documento e as despesas de veículo (HP-D2).</summary>
    private static readonly string[] Documento =
        ["Entidade", "EntidadeRazao", "EntidadeNomeRazao", "TipoDocumento", "Numero", "DataEmissao", "ValorTotal"];

    private static readonly IReadOnlyDictionary<int, string[]> Campos = new Dictionary<int, string[]>
    {
        // Documento pagar/receber — DocumentoFinanceiroBase.cs:1256 (GetProcessoOrigemGerador = Documento)
        [133] = Documento,
        // Liquidação — OperacaoDocumentoBase.cs:1072 (HistoricoProcesso:1092 = Liquidacao; a Reversão herda)
        [132] = ["DataLiquidacao", "ValorLiquidar", "Parcelas", "ParcelasDe", "Entidade", "EntidadeRazao", "EntidadeNomeRazao", "Vencimento"],
        // Estorno — LiquidacaoEstorno.cs:1968
        [296] = ["DataEstorno", "IdLiquidacao", "Parcelas", "ParcelasDe", "Entidade", "EntidadeRazao", "EntidadeNomeRazao", "Vencimento", "ValorLiquidar"],
        // Lançamento caixa/banco — MovimentoFinanceiro.cs:2070
        [196] = ["DataMovimento", "Documento", "Entidade", "EntidadeRazao", "EntidadeNomeRazao", "CaixaBanco"],
        // Movimentação de cheque emitido — ChequeEmitidoMovto.cs:1321
        [500] = ["ContaBancaria", "Cheque", "DataEmissao", "DataVencimento", "Nominal", "DataMovimento", "Entidade", "EntidadeRazao", "EntidadeNomeRazao"],
        // Movimentação de cheque recebido — ChequeRecebidoMovto.cs:1627
        [135] = ["Banco", "Agencia", "Conta", "Cheque", "DataEmissao", "DataVencimento", "Titular", "DataMovimento"],
        // Venda — faturamento/DocumentoVenda.cs:13384
        [130] = ["Entidade", "EntidadeRazao", "EntidadeNomeRazao", "DataEmissao", "NumeroDocumento", "IdDocumentoVenda"],
        // Compra — gestao.compra/Recebimento.cs:4505
        [131] = ["Entidade", "EntidadeRazao", "EntidadeNomeRazao", "DataEmissao", "DataEntrada", "NumeroDocumento", "IdDocumentoCompra"],
        // Cancelamento venda/compra — Base.Distribuicao/CancelamentoDist.cs:1856
        [469] = ["IdDistribuicao", "IdDevolucao", "DataDevolucao"],
        // Movimentação de estoque — gestao.material/MovimentoEstoque.cs:1708
        [335] = ["Datamovimento", "Numerodocumento", "Tipomovimento"],
        // Fechamento de folha — Gestao.RH/FolhaFechamento.cs:761
        [583] = ["Folha", "Competencia"],
        // Transporte — Gestao.Transporte/CTeDocumento.cs:6259
        [1491] = ["TomadorIdNome", "TomadorIdRazao", "TomadorIdNomeRazao", "DataEmissao", "NumeroDocumento", "IdCTeDocumento"],
        // Cancelamento transporte — Gestao.Transporte/CTeDocumentoCancelamento.cs:770
        [1776] = ["IdCTeDocumento", "IdCTeCancelamento", "DataCancelamento"],
        // Nota fiscal serviço — NFSe/NFSeDocumento.cs:3882
        [1850] = ["TomadorNome", "TomadorRazao", "TomadorNomeRazao", "DataEmissao", "NumeroDocumento", "IdNFSeDocumento"],
        // Despesa veículo frota (878) e garagem (1438) — VeiculoMovtoFinanceiro herda DocumentoFinanceiroBase (HP-D2)
        [878] = Documento,
        [1438] = Documento,
    };

    /// <summary>Processos que têm campos, em ordem de número.</summary>
    public static IReadOnlyList<int> Processos { get; } = Campos.Keys.OrderBy(k => k).ToArray();

    /// <summary>GetHistoricoProp: lista vazia quando o processo não tem classe de histórico.</summary>
    public static IReadOnlyList<string> CamposDo(int? idProcesso) =>
        idProcesso is { } id && Campos.TryGetValue(id, out var lista) ? lista : [];

    /// <summary>
    /// ValidarTextoPadrao (HistoricoPadrao.cs:98-112): devolve a primeira marcação inválida, com as chaves, ou null.
    /// Texto nulo passa; processo 0 (ou nulo) torna inválida qualquer marcação (ValidarPropriedade:120);
    /// a comparação não diferencia maiúsculas (Funcoes.MatrizIndexOf(..., true)).
    /// </summary>
    public static string? PrimeiraMarcacaoInvalida(int? idProcesso, string? textoPadrao)
    {
        if (textoPadrao == null)
            return null;

        Regex re = new Regex(RegraHistoricoPattern, RegexOptions.IgnoreCase | RegexOptions.Multiline);
        Match m = re.Match(textoPadrao);

        while (m.Success)
        {
            if (!ValidarPropriedade(idProcesso, m.Value))
                return m.Value;

            m = m.NextMatch();
        }

        return null;
    }

    private static bool ValidarPropriedade(int? idProcesso, string marcacao)
    {
        if ((idProcesso ?? 0) == 0)
            return false;

        string s = marcacao.Substring(1, marcacao.Length - 2); // GetCleanProp:132-135
        return CamposDo(idProcesso).Any(c => string.Equals(c, s, StringComparison.OrdinalIgnoreCase));
    }
}
