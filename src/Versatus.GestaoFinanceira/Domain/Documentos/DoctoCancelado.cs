using Versatus.SharedKernel.Enums;

namespace Versatus.GestaoFinanceira.Domain.Documentos;

// Origem: servidor/objeto de negócio/gestao.financeira/DoctoCancelado.cs (legado, ObjectGenerator)
// Tabela: FINDOCTOCANCELADO (10 colunas, todas NOT NULL) — PK (IDFINDOCTOCANCELADO, IDGLOFILIAL),
// sequencial por filial. Mapa: analysis/E4-documento.md §2.6.
//
// Raiz própria (não é filho do agregado Documento): registro do cancelamento, gravado pelo
// handler na mesma transação do documento (OP-E4-10). Agregado: parcelas canceladas.
// IdOrigem/IdProcessoOrigem: valor gravado quando o cancelamento vem da tela — DÚVIDA-E4-3 (E4-T07).
public class DoctoCancelado
{
    public int IdDoctoCancelado { get; set; }
    public int IdFilial { get; set; }
    public int IdDocumento { get; set; }

    /// <summary>Usuário logado (OP-E4-10).</summary>
    public int IdUsuario { get; set; }

    public DateTime DataMovto { get; set; }

    public string Motivo { get; set; } = string.Empty;

    public DateTime HoraInclusao { get; set; }
    public DateTime DataInclusao { get; set; }

    public int IdOrigem { get; set; }
    public ProcessoOrigem IdProcessoOrigem { get; set; }

    // Agregado: FK_FINDOCTOCANCELADOPARCELA_FINDOCTOCANCELADO — Artigo V.
    private readonly List<DoctoCanceladoParcela> _parcelas = [];
    public IReadOnlyList<DoctoCanceladoParcela> Parcelas => _parcelas.AsReadOnly();

    public void AdicionarParcela(DoctoCanceladoParcela parcela)
    {
        ArgumentNullException.ThrowIfNull(parcela);
        _parcelas.Add(parcela);
    }
}
