using Microsoft.EntityFrameworkCore;
using Versatus.AcessoGlobal.Domain.Services;

namespace Versatus.AcessoGlobal.Infrastructure;

/// <summary>
/// VAL-EN-14 — FEntidade.PermiteExcluirEndereco do legado: o endereço está em alguma venda (VENDOCUMENTO, quatro colunas).
/// </summary>
public sealed class EnderecoUsoVendaSqlServer : IEnderecoUsoVenda
{
    private readonly AcessoGlobalReadDbContext _read;

    public EnderecoUsoVendaSqlServer(AcessoGlobalReadDbContext read) => _read = read;

    public async Task<bool> UsadoAsync(int idEntidadeEndereco, CancellationToken cancellationToken = default) =>
        await _read.Database.SqlQueryRaw<int>(
            "SELECT COUNT(*) AS Value FROM VENDOCUMENTO WHERE IDGLOENTIDADEENDERECO = {0} OR IDGLOENTIDADEENDERECOENTREGA = {0} " +
            "OR IDGLOENTIDADEENDERECORETIRADA = {0} OR IDGLOENTIDADEENDERECOTRIBUTO = {0}", idEntidadeEndereco)
            .SingleAsync(cancellationToken) > 0;
}
