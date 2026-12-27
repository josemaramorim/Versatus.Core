using System.Threading;
using System.Threading.Tasks;
using Versatus.Framework.Context;

namespace Versatus.Framework.Sequences;

/// <summary>
/// Gerador de sequencial (legado: GeradorSequencial.ProximoSequencial / SetSequencial). O escopo vem do tipo: Empresa
/// usa a empresa logada, Filial a filial logada, Geral nenhum dos dois. O número é gravado na transação aberta pelo
/// chamador (ver <see cref="Repositories.IParticipanteTransacao"/>).
/// </summary>
public class GeradorSequencialService : IGeradorSequencial
{
    private readonly ISequenciaRepository _repository;
    private readonly IContextoExecucao _contexto;

    public GeradorSequencialService(ISequenciaRepository repository, IContextoExecucao contexto)
    {
        _repository = repository;
        _contexto = contexto;
    }

    public Task<int> ProximoAsync(string nomeObjeto, SequencialTipo tipo, CancellationToken cancellationToken = default)
        => _repository.ProximoAsync(nomeObjeto, tipo, IdEmpresa(tipo), IdFilial(tipo), cancellationToken);

    public Task SetValorAsync(string nomeObjeto, SequencialTipo tipo, int novoValor, CancellationToken cancellationToken = default)
        => _repository.DefinirValorAsync(nomeObjeto, tipo, IdEmpresa(tipo), IdFilial(tipo), novoValor, cancellationToken);

    // GetWhereSequencialItem: Empresa → IDGLOEMPRESA = empresa e IDGLOFILIAL nula; Filial → o contrário; Geral → sem filtro
    private int? IdEmpresa(SequencialTipo tipo) => tipo == SequencialTipo.Empresa ? _contexto.IdEmpresa : null;

    private int? IdFilial(SequencialTipo tipo) => tipo == SequencialTipo.Filial ? _contexto.IdFilial : null;
}
