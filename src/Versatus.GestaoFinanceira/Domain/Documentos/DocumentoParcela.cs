using Versatus.GestaoFinanceira.Domain.Bases;
using Versatus.SharedKernel.Enums;

namespace Versatus.GestaoFinanceira.Domain.Documentos;

// Origem: servidor/objeto de negócio/gestao.financeira/DocumentoParcela.cs (legado, `DocumentoParcela : ParcelaBase`)
// Tabela: FINDOCUMENTOPARCELA (55 colunas, 54 mapeadas) — PK (IDGLOFILIAL, IDFINDOCUMENTOPARCELA),
// filial em 1º; sequencial por filial. Mapa: analysis/E4-parcela.md §2.1.
//
// O título (RN-05-001). Filho do agregado Documento; os movimentos (FINDOCUMENTOMOVTO) são
// agregado desta parcela (a FK do movimento é para a parcela).
//
// POCO SÓ DE DADOS (Artigo III). Validações VAL-E4-27..43 e operações OP-E4-17..28 vivem nos
// serviços/handlers. DocumentoParcelaManutencao NÃO vira POCO: é escrita parcial desta linha (OP-E4-22).
//
// - A tabela tem a trigger TRGFINDOCUMENTOPARCELA (estatística do cliente, uma linha por comando —
//   §4, OP-E4-28): declarada no mapping; gravar uma parcela por comando é decidido no E4-T07
//   (DÚVIDA-E4-6).
// - IDGLOINDICEECONOMICO não é mapeada: o legado nunca grava (Q2, DÚVIDA-E4-9 — decisão do
//   usuário 2026-12-23).
// - [E14] Colunas de boleto/remessa: mapeadas aqui (a tabela é uma só), escritas só pelo E14 (CLR-03).
// - Da base: IdFormaPagamento, ParcelaLiquidada, DataVencimentoDefinida, PercentualDivisao e
//   PercentualDivisaoNovo não têm coluna (são de cálculo em memória) — ignorados no mapping.
public class DocumentoParcela : ParcelaBase
{
    public int IdDocumentoParcela { get; set; }
    public int IdFilial { get; set; }
    public int IdDocumento { get; set; }

    /// <summary>true ao criar.</summary>
    public bool Ativo { get; set; }

    /// <summary>Tipo de registro; nasce Normal.</summary>
    public RegistroDocumentoTipo TipoRegistro { get; set; }

    /// <summary>Escrito pelo movimento (OP-E4-23).</summary>
    public decimal? ValorLiquidado { get; set; }

    /// <summary>Escrito pela reversão (E8).</summary>
    public decimal? ValorRevertido { get; set; }

    /// <summary>Calculado ao gravar (CALC-E4-15, Q19).</summary>
    public decimal? ValorConvertido { get; set; }

    /// <summary>Movimento (OP-E4-23, Q7).</summary>
    public DateTime? DataUltimaLiquidacao { get; set; }

    /// <summary>Recebe o total de itens SEM conversão — nome trocado no legado (Q5).</summary>
    public decimal? ItemFinanceiroConvertido { get; set; }

    /// <summary>Recebe o total de itens CONVERTIDO — nome trocado no legado (Q5).</summary>
    public decimal? ItemFinanceiro { get; set; }

    public DateTime? HoraCobranca { get; set; }

    // Aprovação da parcela a pagar (E14-T06).
    public int? IdUsuarioAprovacao { get; set; }
    public DateTime? DataAprovacao { get; set; }
    public DateTime? HoraAprovacao { get; set; }
    public bool DocumentoAprovado { get; set; }

    // Dados do favorecido (depósito).
    public string? NumeroAgencia { get; set; }
    public string? DigitoAgencia { get; set; }
    public string? ContaCorrente { get; set; }
    public string? DigitoConta { get; set; }
    public string? Favorecido { get; set; }
    public string? TipoConta { get; set; }
    public string? CpfCnpjFavorecido { get; set; }
    public string? Complemento { get; set; }

    /// <summary>Última programação de cobrança (E12).</summary>
    public int? IdProgramacaoCobrancaUltimo { get; set; }

    // [E14] Boleto / remessa.
    public bool Boleto { get; set; }
    public string? NossoNumero { get; set; }
    public string? NossoNumeroDigito { get; set; }
    public string? CodigoBarras { get; set; }
    public string? LinhaDigitavel { get; set; }
    public string? CodigoBarraFormatado { get; set; }
    public string? NossoNumeroFormatado { get; set; }
    public string? AgenciaCodigoCedenteFormatado { get; set; }
    public string? NomeArquivoRemessa { get; set; }
    public DateTime? DataArquivoRemessa { get; set; }
    public DateTime? HoraArquivoRemessa { get; set; }
    public DateTime? DataProcessamentoBoleto { get; set; }
    public string? InstrucaoComplementar { get; set; }
    public string? MensagemErroEnvioEmailBoleto { get; set; }

    /// <summary>[E14] StatusEnvioMailNFE do legado (nasce AguardandoEnvio); o enum entra com o E14.</summary>
    public int? StatusEnvioEmailBoleto { get; set; }

    public decimal? NossoNumeroSequencial { get; set; }
    public bool? Remessa { get; set; }

    // Agregado: movimentos da parcela (FK_FINDOCUMENTOMOVTO_FINDOCUMENTOPARCELA) — Artigo V.
    private readonly List<DocumentoMovto> _movimentos = [];
    public IReadOnlyList<DocumentoMovto> Movimentos => _movimentos.AsReadOnly();

    public void AdicionarMovimento(DocumentoMovto movimento)
    {
        ArgumentNullException.ThrowIfNull(movimento);
        _movimentos.Add(movimento);
    }
}
