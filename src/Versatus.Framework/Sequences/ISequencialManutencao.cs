using System.Threading;
using System.Threading.Tasks;

namespace Versatus.Framework.Sequences;

/// <summary>
/// Manutenção da linha de GLOSEQUENCIAL de um objeto que liga ou desliga o próprio sequencial (TD-B1, E5-T09b0b):
/// o tipo de documento com "Gerar sequencial" (TipoDocumento.UpdateSequencial / RemoverSequencial / RetornarSequencialIniciado).
/// Grava na transação aberta do chamador, como o <see cref="ISequenciaRepository"/>.
/// </summary>
public interface ISequencialManutencao
{
    /// <summary>Cria a linha de GLOSEQUENCIAL se não existir (o mesmo caminho do GetSequencialPai), sem itens.</summary>
    Task GarantirAsync(string nomeObjeto, SequencialTipo tipo, CancellationToken cancellationToken = default);

    /// <summary>Remove os itens de GLOSEQUENCIALITEM e depois a linha de GLOSEQUENCIAL, se existir (ObjectMaster.ExecutarExcluir).</summary>
    Task RemoverAsync(string nomeObjeto, CancellationToken cancellationToken = default);

    /// <summary>A linha existe e o primeiro item tem NUMERO &gt; 0 (RetornarSequencialIniciado).</summary>
    Task<bool> IniciadoAsync(string nomeObjeto, CancellationToken cancellationToken = default);
}
