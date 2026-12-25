using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Storage;
using Moq;
using Versatus.Framework.Context;
using Versatus.GestaoFinanceira.Domain.Documentos;
using Versatus.GestaoFinanceira.Domain.DTOs;
using Versatus.GestaoFinanceira.Domain.Repositories;
using Versatus.GestaoFinanceira.Domain.Services;
using Versatus.GestaoFinanceira.Infrastructure;
using Versatus.GestaoFinanceira.Infrastructure.Repositories;
using Versatus.SharedKernel.Enums;

namespace Versatus.GestaoFinanceira.Tests.E4;

/// <summary>
/// Banco InMemory compartilhado entre o contexto de escrita e o de leitura (CQRS leve) e fábricas de
/// documento/parcela/movimento para os testes do E4.
/// </summary>
internal sealed class CenarioE4 : IDisposable
{
    public const int Filial = 10;
    public static readonly DateTime Emissao = new(2026, 12, 23);

    private readonly string _banco = Guid.NewGuid().ToString();
    private readonly InMemoryDatabaseRoot _raiz = new();
    private readonly DbContextOptions<GestaoFinanceiraDbContext> _opcoesEscrita;

    public GestaoFinanceiraDbContext Context { get; }
    public GestaoFinanceiraReadDbContext ReadContext { get; }
    public Mock<IContextoExecucao> Contexto { get; } = new();

    /// <summary>Nomes da grade (E4-T09a1): por padrão, nenhum nome encontrado.</summary>
    public Mock<ILookupFinanceiroConsulta> Nomes { get; } = new();

    public CenarioE4()
    {
        _opcoesEscrita = new DbContextOptionsBuilder<GestaoFinanceiraDbContext>()
            .UseInMemoryDatabase(_banco, _raiz)
            .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning))
            .Options;
        Context = new GestaoFinanceiraDbContext(_opcoesEscrita);
        ReadContext = new GestaoFinanceiraReadDbContext(new DbContextOptionsBuilder<GestaoFinanceiraReadDbContext>()
            .UseInMemoryDatabase(_banco, _raiz)
            .Options);
        Contexto.SetupGet(x => x.IdFilial).Returns(Filial);
        Nomes.Setup(x => x.ObterNomesEntidadesAsync(It.IsAny<IReadOnlyCollection<int>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Array.Empty<ItemLookupDto>());
        Nomes.Setup(x => x.ObterDescricoesOperacoesAsync(It.IsAny<IReadOnlyCollection<int>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Array.Empty<ItemLookupDto>());
        Nomes.Setup(x => x.ObterSiglasTiposDocumentoAsync(It.IsAny<IReadOnlyCollection<int>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Array.Empty<ItemLookupDto>());
    }

    public DocumentoService Service() => new(new DocumentoRepository(Context, ReadContext), Contexto.Object, Nomes.Object);

    public async Task SemearAsync(params object[] entidades)
    {
        await using var ctx = new GestaoFinanceiraDbContext(_opcoesEscrita);
        ctx.AddRange(entidades);
        await ctx.SaveChangesAsync();
    }

    public static Documento Documento(int id, int filial = Filial, decimal valor = 300m, int entidade = 99,
        PagarReceberTipo pagarReceber = PagarReceberTipo.Receber, SituacaoDocumento situacao = SituacaoDocumento.Aberto,
        string? numero = null, DateTime? emissao = null) => new()
    {
        IdDocumento = id,
        IdFilial = filial,
        IdTipoDocumento = 3,
        NumeroDocumento = numero ?? $"DOC-{id}",
        IdOperacao = 4,
        IdSituacao = situacao,
        IdCondicaoPagamento = 5,
        IdIndiceEconomico = 1,
        IdIndiceConversao = 1,
        IdEntidade = entidade,
        PagarReceber = pagarReceber,
        DataEmissao = emissao ?? Emissao,
        Valor = valor,
        ValorParcelado = valor,
        IdProcessoOrigem = ProcessoOrigem.Documento,
        DataInclusao = Emissao,
        HoraInclusao = Emissao,
        DataAlteracao = Emissao,
        HoraAlteracao = Emissao,
    };

    public static DocumentoParcela Parcela(int id, int idDocumento, int numero, decimal valor, DateTime vencimento,
        int filial = Filial, int portador = 2, bool boleto = false, SituacaoDocumento situacao = SituacaoDocumento.Aberto) => new()
    {
        IdDocumentoParcela = id,
        IdFilial = filial,
        IdDocumento = idDocumento,
        NumeroParcela = numero,
        Ativo = true,
        IdSituacao = situacao,
        TipoRegistro = RegistroDocumentoTipo.Normal,
        IdPortador = portador,
        IdFormaCobrancaParcela = 6,
        DataVencimento = vencimento,
        Valor = valor,
        Boleto = boleto,
    };

    public static DocumentoMovto Movimento(int id, int idParcela, ProcessoOrigem processo, int idOrigem, int filial = Filial) => new()
    {
        IdDocumentoMovto = id,
        IdFilialMovimento = filial,
        IdFilial = filial,
        IdDocumentoParcela = idParcela,
        IdOperacao = 4,
        TipoMovimento = TipoDocumentoMovimento.Liquidacao,
        IdIndiceLiquidacao = 1,
        DataMovimento = Emissao,
        Valor = 10m,
        ValorMovimento = 10m,
        IdPortador = 2,
        IdProcessoOrigem = processo,
        IdOrigem = idOrigem,
    };

    public void Dispose()
    {
        Context.Dispose();
        ReadContext.Dispose();
    }
}
