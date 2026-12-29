namespace Versatus.AcessoGlobal.Tests;

/// <summary>
/// Testes que gravam no banco de dev com rollback (sequencial e tabelas reais) rodam em sequência, não em paralelo:
/// duas transações abertas ao mesmo tempo no mesmo sequencial podem travar uma na outra.
/// </summary>
[CollectionDefinition(Nome, DisableParallelization = true)]
public sealed class BancoRealColecao
{
    public const string Nome = "BancoReal";
}
