using Microsoft.EntityFrameworkCore;
using Versatus.GestaoFinanceira.Domain.DTOs;
using Versatus.GestaoFinanceira.Domain.Documentos;
using Versatus.GestaoFinanceira.Domain.Repositories;
using Versatus.SharedKernel.Enums;

namespace Versatus.GestaoFinanceira.Infrastructure.Repositories;

// Origem: DocumentoParcela.cs (Retornar × 3, RetornarListaMovtoParcela), DocumentoParcelaLista.cs
// (ParcelaMovto, ParcelaBoleto, RetornaDocumentoParcela) e a carga do Documento pelo Gentle.
// Tabelas: FINDOCUMENTO e filhos, FINDOCUMENTOPARCELA, FINDOCUMENTOMOVTO, FINDOCTOMOVTOITEMFINANCEIRO;
// GLOTIPOENUMERADO só leitura (Artigo VIII). OP-E4-27 (matriz-rot.md#E4-parcela).
public class DocumentoRepository(GestaoFinanceiraDbContext context, GestaoFinanceiraReadDbContext readContext)
    : GestaoFinanceiraRepositorioBase<Documento>(context, readContext), IDocumentoRepository
{
    public async Task<IReadOnlyList<Documento>> ListarAsync(int idFilial, FiltroDocumentoDto filtro, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(filtro);
        var consulta = ReadDbSet.Where(d => d.IdFilial == idFilial);

        if (filtro.IdEntidade is { } entidade)
            consulta = consulta.Where(d => d.IdEntidade == entidade);
        if (filtro.PagarReceber is { } pagarReceber)
            consulta = consulta.Where(d => d.PagarReceber == pagarReceber);
        if (filtro.IdSituacao is { } situacao)
            consulta = consulta.Where(d => d.IdSituacao == situacao);
        if (filtro.IdOperacao is { } operacao)
            consulta = consulta.Where(d => d.IdOperacao == operacao);
        if (!string.IsNullOrWhiteSpace(filtro.NumeroDocumento))
        {
            var numero = filtro.NumeroDocumento.Trim();
            consulta = consulta.Where(d => d.NumeroDocumento != null && d.NumeroDocumento.Contains(numero));
        }
        if (filtro.EmissaoDe is { } emissaoDe)
            consulta = consulta.Where(d => d.DataEmissao >= emissaoDe.Date);
        if (filtro.EmissaoAte is { } emissaoAte)
            consulta = consulta.Where(d => d.DataEmissao < emissaoAte.Date.AddDays(1));
        if (filtro.VencimentoDe is not null || filtro.VencimentoAte is not null)
        {
            var de = filtro.VencimentoDe?.Date ?? DateTime.MinValue;
            var ate = filtro.VencimentoAte?.Date.AddDays(1) ?? DateTime.MaxValue;
            consulta = consulta.Where(d => ReadContext.DocumentoParcelas.Any(p =>
                p.IdFilial == d.IdFilial && p.IdDocumento == d.IdDocumento && p.DataVencimento >= de && p.DataVencimento < ate));
        }

        return await consulta.OrderBy(d => d.IdDocumento).ToListAsync(cancellationToken);
    }

    public Task<Documento?> ObterAsync(int idDocumento, int idFilial, CancellationToken cancellationToken = default)
        => ReadDbSet.FirstOrDefaultAsync(d => d.IdDocumento == idDocumento && d.IdFilial == idFilial, cancellationToken);

    public Task<Documento?> ObterCompletoAsync(int idDocumento, int idFilial, CancellationToken cancellationToken = default)
        => ReadDbSet
            .Include(d => d.Parcelas).ThenInclude(p => p.Movimentos).ThenInclude(m => m.ItensFinanceiros)
            .Include(d => d.Tributos)
            .Include(d => d.ItensFinanceiros)
            .Include(d => d.Comissionados)
            .Include(d => d.Cartao)
            .FirstOrDefaultAsync(d => d.IdDocumento == idDocumento && d.IdFilial == idFilial, cancellationToken);

    public async Task<IReadOnlyList<ParcelaComDocumento>> ListarParcelasAsync(int idFilial, FiltroParcelaDto filtro,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(filtro);
        var consulta = from p in ReadContext.DocumentoParcelas
                       join d in ReadContext.Documentos on new { p.IdDocumento, p.IdFilial } equals new { d.IdDocumento, d.IdFilial }
                       where p.IdFilial == idFilial
                       select new { p, d.NumeroDocumento, d.IdEntidade, d.PagarReceber };

        if (filtro.IdEntidade is { } entidade)
            consulta = consulta.Where(x => x.IdEntidade == entidade);
        if (filtro.IdSituacao is { } situacao)
            consulta = consulta.Where(x => x.p.IdSituacao == situacao);
        if (filtro.IdPortador is { } portador)
            consulta = consulta.Where(x => x.p.IdPortador == portador);
        if (filtro.VencimentoDe is { } de)
            consulta = consulta.Where(x => x.p.DataVencimento >= de.Date);
        if (filtro.VencimentoAte is { } ate)
            consulta = consulta.Where(x => x.p.DataVencimento < ate.Date.AddDays(1));
        if (filtro.Boleto is { } boleto)
            consulta = consulta.Where(x => x.p.Boleto == boleto);

        var linhas = await consulta
            .OrderBy(x => x.p.DataVencimento).ThenBy(x => x.p.IdDocumento).ThenBy(x => x.p.NumeroParcela)
            .ToListAsync(cancellationToken);

        return [.. linhas.Select(x => new ParcelaComDocumento(x.p, x.NumeroDocumento, x.IdEntidade, x.PagarReceber))];
    }

    public Task<DocumentoParcela?> ObterParcelaAsync(int idFilial, int idDocumentoParcela, CancellationToken cancellationToken = default)
        => ReadContext.DocumentoParcelas
            .Include(p => p.Movimentos).ThenInclude(m => m.ItensFinanceiros)
            .FirstOrDefaultAsync(p => p.IdFilial == idFilial && p.IdDocumentoParcela == idDocumentoParcela, cancellationToken);

    public Task<DocumentoParcela?> ObterParcelaPorNumeroAsync(int idDocumento, int numeroParcela, int idFilial,
        CancellationToken cancellationToken = default)
        => ReadContext.DocumentoParcelas
            .FirstOrDefaultAsync(p => p.IdFilial == idFilial && p.IdDocumento == idDocumento && p.NumeroParcela == numeroParcela, cancellationToken);

    public async Task<IReadOnlyList<DocumentoMovto>> ListarMovimentosDaParcelaAsync(int idFilial, int idDocumentoParcela,
        CancellationToken cancellationToken = default)
        => await ReadContext.DocumentoMovtos
            .Include(m => m.ItensFinanceiros)
            .Where(m => m.IdFilial == idFilial && m.IdDocumentoParcela == idDocumentoParcela)
            .OrderBy(m => m.IdDocumentoMovto)
            .ToListAsync(cancellationToken);

    public Task<bool> PossuiMovimentoAsync(int idDocumento, int idFilial, CancellationToken cancellationToken = default)
        => (from m in ReadContext.DocumentoMovtos
            join p in ReadContext.DocumentoParcelas on new { m.IdFilial, m.IdDocumentoParcela } equals new { p.IdFilial, p.IdDocumentoParcela }
            where p.IdFilial == idFilial && p.IdDocumento == idDocumento
            select m).AnyAsync(cancellationToken);

    public Task<bool> PossuiBoletoAsync(int idDocumento, int idFilial, CancellationToken cancellationToken = default)
        => ReadContext.DocumentoParcelas.AnyAsync(p => p.IdFilial == idFilial && p.IdDocumento == idDocumento && p.Boleto, cancellationToken);

    public Task<bool> ExisteNumeroDocumentoAsync(int idFilial, int idEntidade, int idTipoDocumento, string numeroDocumento,
        PagarReceberTipo pagarReceber, int idDocumentoIgnorar, CancellationToken cancellationToken = default)
        => ReadContext.Documentos.AnyAsync(d => d.IdSituacao != SituacaoDocumento.Cancelado
            && d.IdFilial == idFilial && d.IdEntidade == idEntidade && d.IdTipoDocumento == idTipoDocumento
            && d.NumeroDocumento == numeroDocumento && d.PagarReceber == pagarReceber
            && d.IdDocumento != idDocumentoIgnorar, cancellationToken);

    public async Task<string?> ObterDescricaoEnumeradoAsync(int idEnumerado, CancellationToken cancellationToken = default)
        => (await ReadContext.Database
            .SqlQuery<string>($"SELECT DESCRICAO AS Value FROM GLOTIPOENUMERADO WHERE IDGLOTIPOENUMERADO = {idEnumerado}")
            .ToListAsync(cancellationToken))
            .FirstOrDefault();
}
