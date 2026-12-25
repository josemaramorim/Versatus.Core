using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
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
    public Task<IDbContextTransaction> IniciarTransacaoAsync(CancellationToken cancellationToken = default)
        => Context.Database.BeginTransactionAsync(cancellationToken);

    /// <summary>
    /// Estados marcados entidade a entidade, sem detecção automática de mudanças: assim o SaveChanges de cada
    /// passo só leva o que foi marcado (documento; cada parcela; os demais filhos) e cada parcela vira um
    /// comando próprio. Os removidos são marcados com as instâncias gravadas, antes de rastrear o documento
    /// (sem principal rastreado não há fixup na coleção do documento novo).
    /// </summary>
    public async Task GravarAsync(Documento documento, Documento? persistido, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(documento);

        var tracker = Context.ChangeTracker;
        var detectar = tracker.AutoDetectChangesEnabled;
        tracker.AutoDetectChangesEnabled = false;
        try
        {
            tracker.Clear();

            if (persistido is not null)
            {
                await ExcluirRemovidosAsync(documento, persistido, cancellationToken);
                tracker.Clear();
            }

            Marcar(documento, persistido is null ? EntityState.Added : EntityState.Modified);
            await Context.SaveChangesAsync(cancellationToken);

            foreach (var parcela in documento.Parcelas)
            {
                var gravada = persistido?.Parcelas.Any(p => p.IdDocumentoParcela == parcela.IdDocumentoParcela) == true;
                Marcar(parcela, gravada ? EntityState.Modified : EntityState.Added);
                await Context.SaveChangesAsync(cancellationToken);   // 1 parcela por comando (OP-E4-28)
            }

            foreach (var tributo in documento.Tributos)
                Marcar(tributo, persistido?.Tributos.Any(t => t.IdTributo == tributo.IdTributo) == true ? EntityState.Modified : EntityState.Added);
            foreach (var item in documento.ItensFinanceiros)
                Marcar(item, persistido?.ItensFinanceiros.Any(i => i.IdDoctoItemFinanceiro == item.IdDoctoItemFinanceiro) == true
                    ? EntityState.Modified : EntityState.Added);
            foreach (var comissionado in documento.Comissionados)
                Marcar(comissionado, persistido?.Comissionados.Any(c => c.IdComissionado == comissionado.IdComissionado) == true
                    ? EntityState.Modified : EntityState.Added);

            // PersistirDocumentoCartao — só no movimento de cartão.
            if (documento.PagarReceber == PagarReceberTipo.MovimentoCartao && documento.Cartao is { } cartao)
                Marcar(cartao, persistido?.Cartao is not null ? EntityState.Modified : EntityState.Added);

            await Context.SaveChangesAsync(cancellationToken);
        }
        finally
        {
            tracker.Clear();
            tracker.AutoDetectChangesEnabled = detectar;
        }
    }

    private async Task ExcluirRemovidosAsync(Documento documento, Documento persistido, CancellationToken cancellationToken)
    {
        // Parcelas: um comando por parcela (a trigger também trata o DELETE). Parcela com movimento é recusada pela FK.
        foreach (var parcela in persistido.Parcelas.Where(p => documento.Parcelas.All(n => n.IdDocumentoParcela != p.IdDocumentoParcela)))
        {
            Marcar(parcela, EntityState.Deleted);
            await Context.SaveChangesAsync(cancellationToken);
        }

        foreach (var tributo in persistido.Tributos.Where(t => documento.Tributos.All(n => n.IdTributo != t.IdTributo)))
            Marcar(tributo, EntityState.Deleted);
        foreach (var item in persistido.ItensFinanceiros.Where(i => documento.ItensFinanceiros.All(n => n.IdDoctoItemFinanceiro != i.IdDoctoItemFinanceiro)))
            Marcar(item, EntityState.Deleted);
        foreach (var comissionado in persistido.Comissionados.Where(c => documento.Comissionados.All(n => n.IdComissionado != c.IdComissionado)))
            Marcar(comissionado, EntityState.Deleted);

        await Context.SaveChangesAsync(cancellationToken);
    }

    public async Task ExcluirAsync(Documento persistido, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(persistido);

        var tracker = Context.ChangeTracker;
        var detectar = tracker.AutoDetectChangesEnabled;
        tracker.AutoDetectChangesEnabled = false;
        try
        {
            tracker.Clear();

            // Nenhum outro filho referencia a parcela (FKs do banco de dev): parcelas primeiro, uma por comando.
            foreach (var parcela in persistido.Parcelas)
            {
                Marcar(parcela, EntityState.Deleted);
                await Context.SaveChangesAsync(cancellationToken);
                tracker.Clear();
            }

            foreach (var tributo in persistido.Tributos)
                Marcar(tributo, EntityState.Deleted);
            foreach (var item in persistido.ItensFinanceiros)
                Marcar(item, EntityState.Deleted);
            foreach (var comissionado in persistido.Comissionados)   // OP-E4-13 (comissão: porta pendente)
                Marcar(comissionado, EntityState.Deleted);
            if (persistido.Cartao is { } cartao)
                Marcar(cartao, EntityState.Deleted);
            await Context.SaveChangesAsync(cancellationToken);
            tracker.Clear();

            Marcar(persistido, EntityState.Deleted);
            await Context.SaveChangesAsync(cancellationToken);
        }
        finally
        {
            tracker.Clear();
            tracker.AutoDetectChangesEnabled = detectar;
        }
    }

    public async Task GravarCancelamentoAsync(Documento documento, IReadOnlyList<DocumentoParcela> parcelasCanceladas, DoctoCancelado cancelamento,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(documento);
        ArgumentNullException.ThrowIfNull(parcelasCanceladas);
        ArgumentNullException.ThrowIfNull(cancelamento);

        var tracker = Context.ChangeTracker;
        var detectar = tracker.AutoDetectChangesEnabled;
        tracker.AutoDetectChangesEnabled = false;
        try
        {
            tracker.Clear();

            foreach (var parcela in parcelasCanceladas)
            {
                var entrada = Context.Entry(parcela);
                entrada.State = EntityState.Unchanged;
                entrada.Property(p => p.ValorCancelado).IsModified = true;
                entrada.Property(p => p.IdSituacao).IsModified = true;
                await Context.SaveChangesAsync(cancellationToken);   // 1 parcela por comando (OP-E4-28)
                tracker.Clear();
            }

            var doc = Context.Entry(documento);
            doc.State = EntityState.Unchanged;
            doc.Property(d => d.ValorCancelado).IsModified = true;
            doc.Property(d => d.IdSituacao).IsModified = true;
            await Context.SaveChangesAsync(cancellationToken);
            tracker.Clear();

            Marcar(cancelamento, EntityState.Added);
            foreach (var parcela in cancelamento.Parcelas)
                Marcar(parcela, EntityState.Added);
            await Context.SaveChangesAsync(cancellationToken);
        }
        finally
        {
            tracker.Clear();
            tracker.AutoDetectChangesEnabled = detectar;
        }
    }

    public Task<bool> PossuiCancelamentoAsync(int idDocumento, int idFilial, CancellationToken cancellationToken = default)
        => ReadContext.DoctosCancelados.AnyAsync(c => c.IdFilial == idFilial && c.IdDocumento == idDocumento, cancellationToken);

    private void Marcar(object entidade, EntityState estado) => Context.Entry(entidade).State = estado;

    public async Task AtualizarDocumentoManutencaoAsync(Documento documento, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(documento);
        await AtualizarColunasAsync(documento, entrada =>
        {
            entrada.Property(d => d.NumeroDocumento).IsModified = true;
            entrada.Property(d => d.NumeroCedente).IsModified = true;
            entrada.Property(d => d.Historico).IsModified = true;
        }, cancellationToken);
    }

    public async Task AtualizarParcelaManutencaoAsync(DocumentoParcela parcela, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(parcela);
        await AtualizarColunasAsync(parcela, entrada =>
        {
            entrada.Property(p => p.Boleto).IsModified = true;
            entrada.Property(p => p.Remessa).IsModified = true;
            entrada.Property(p => p.IdPortador).IsModified = true;
            entrada.Property(p => p.IdFormaCobrancaParcela).IsModified = true;
            entrada.Property(p => p.IdBanco).IsModified = true;
            entrada.Property(p => p.NumeroAgencia).IsModified = true;
            entrada.Property(p => p.DigitoAgencia).IsModified = true;
            entrada.Property(p => p.ContaCorrente).IsModified = true;
            entrada.Property(p => p.DigitoConta).IsModified = true;
            entrada.Property(p => p.Favorecido).IsModified = true;
            entrada.Property(p => p.TipoConta).IsModified = true;
            entrada.Property(p => p.CpfCnpjFavorecido).IsModified = true;
            entrada.Property(p => p.Complemento).IsModified = true;
            entrada.Property(p => p.AVista).IsModified = true;
            entrada.Property(p => p.NomeArquivoRemessa).IsModified = true;
            entrada.Property(p => p.DataArquivoRemessa).IsModified = true;
            entrada.Property(p => p.HoraArquivoRemessa).IsModified = true;
            entrada.Property(p => p.IdCaixaBancoParcela).IsModified = true;
            entrada.Property(p => p.NossoNumero).IsModified = true;
            entrada.Property(p => p.NossoNumeroDigito).IsModified = true;
            entrada.Property(p => p.NossoNumeroSequencial).IsModified = true;
            entrada.Property(p => p.CodigoBarras).IsModified = true;
        }, cancellationToken);
    }

    public async Task GravarItensFinanceirosManutencaoAsync(IReadOnlyList<DoctoItemFinanceiro> gravar, IReadOnlyCollection<int> idsGravados,
        IReadOnlyList<DoctoItemFinanceiro> excluir, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(gravar);
        ArgumentNullException.ThrowIfNull(idsGravados);
        ArgumentNullException.ThrowIfNull(excluir);

        var tracker = Context.ChangeTracker;
        var detectar = tracker.AutoDetectChangesEnabled;
        tracker.AutoDetectChangesEnabled = false;
        try
        {
            tracker.Clear();
            foreach (var item in gravar)   // na ordem da lista, como o laço da tela
                Marcar(item, idsGravados.Contains(item.IdDoctoItemFinanceiro) ? EntityState.Modified : EntityState.Added);
            foreach (var item in excluir)
                Marcar(item, EntityState.Deleted);
            await Context.SaveChangesAsync(cancellationToken);
        }
        finally
        {
            tracker.Clear();
            tracker.AutoDetectChangesEnabled = detectar;
        }
    }

    /// <summary>
    /// Escrita parcial (DocumentoManutencao / DocumentoParcelaManutencao): a entidade entra como Unchanged e só as
    /// colunas marcadas vão no UPDATE, num comando próprio (a trigger da parcela trata uma linha por comando).
    /// </summary>
    private async Task AtualizarColunasAsync<T>(T entidade, Action<Microsoft.EntityFrameworkCore.ChangeTracking.EntityEntry<T>> marcar,
        CancellationToken cancellationToken) where T : class
    {
        var tracker = Context.ChangeTracker;
        var detectar = tracker.AutoDetectChangesEnabled;
        tracker.AutoDetectChangesEnabled = false;
        try
        {
            tracker.Clear();
            var entrada = Context.Entry(entidade);
            entrada.State = EntityState.Unchanged;
            marcar(entrada);
            await Context.SaveChangesAsync(cancellationToken);
        }
        finally
        {
            tracker.Clear();
            tracker.AutoDetectChangesEnabled = detectar;
        }
    }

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
                       select new { p, d.NumeroDocumento, d.IdEntidade, d.PagarReceber, d.IdTipoDocumento, d.DataEmissao };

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
        // E4-T09b — SelecaoDocumento.AdicionarFiltros: ação, emissão (PropriedadeDataFiltro) e número do documento.
        if (filtro.PagarReceber is { } pagarReceber)
            consulta = consulta.Where(x => x.PagarReceber == pagarReceber);
        if (filtro.EmissaoDe is { } emissaoDe)
            consulta = consulta.Where(x => x.DataEmissao >= emissaoDe.Date);
        if (filtro.EmissaoAte is { } emissaoAte)
            consulta = consulta.Where(x => x.DataEmissao < emissaoAte.Date.AddDays(1));
        if (!string.IsNullOrWhiteSpace(filtro.NumeroDocumento))
        {
            var numero = filtro.NumeroDocumento.Trim();
            consulta = consulta.Where(x => x.NumeroDocumento != null && x.NumeroDocumento.Contains(numero));
        }

        var linhas = await consulta
            .OrderBy(x => x.p.DataVencimento).ThenBy(x => x.p.IdDocumento).ThenBy(x => x.p.NumeroParcela)
            .ToListAsync(cancellationToken);

        return [.. linhas.Select(x => new ParcelaComDocumento(x.p, x.NumeroDocumento, x.IdEntidade, x.PagarReceber, x.IdTipoDocumento))];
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
