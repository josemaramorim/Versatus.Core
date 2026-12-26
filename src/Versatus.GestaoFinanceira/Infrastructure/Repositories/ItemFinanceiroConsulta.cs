using Microsoft.EntityFrameworkCore;
using Versatus.GestaoFinanceira.Domain.Repositories;

namespace Versatus.GestaoFinanceira.Infrastructure.Repositories;

/// <summary>Adapter SQL só leitura de <see cref="IItemFinanceiroConsulta"/> (E5-T04a).</summary>
public class ItemFinanceiroConsulta(GestaoFinanceiraReadDbContext readContext) : IItemFinanceiroConsulta
{
    public async Task<int?> ObterTipoClasseAsync(int idClasse, int idFilial, CancellationToken cancellationToken = default)
        => (await readContext.Database.SqlQuery<int>($"""
            SELECT IDTIPO AS Value FROM FINCLASSE WHERE IDFINCLASSE = {idClasse} AND IDGLOFILIAL = {idFilial}
            """).ToListAsync(cancellationToken)).Cast<int?>().FirstOrDefault();

    // As FKs para FINITEMFINANCEIRO no banco (sys.foreign_key_columns), menos FINITEMFINANCEIROOPERACAO.
    public async Task<bool> ItemEmUsoAsync(int idItemFinanceiro, CancellationToken cancellationToken = default)
        => (await readContext.Database.SqlQuery<int>($"""
            SELECT CASE WHEN
                   EXISTS (SELECT 1 FROM DISITEMFINANCEIRO WHERE IDFINITEMFINANCEIRO = {idItemFinanceiro})
                OR EXISTS (SELECT 1 FROM FINCONTABANCARIA WHERE IDFINITEMFINANCEIROMULTA = {idItemFinanceiro}
                           OR IDFINITEMFINANCEIROJUROS = {idItemFinanceiro} OR IDFINITEMFINANCEIRODESCONTO = {idItemFinanceiro})
                OR EXISTS (SELECT 1 FROM FINDOCTOITEMFINANCEIRO WHERE IDFINITEMFINANCEIRO = {idItemFinanceiro})
                OR EXISTS (SELECT 1 FROM FINDOCTOMOVTOITEMFINANCEIRO WHERE IDFINITEMFINANCEIRO = {idItemFinanceiro})
                OR EXISTS (SELECT 1 FROM FINREVERSAOITEMFINANCEIRO WHERE IDFINITEMFINANCEIRO = {idItemFinanceiro})
                OR EXISTS (SELECT 1 FROM GLOOPERACAOMOVIMENTOCARTAO WHERE IDFINITEMFINANCEIRO = {idItemFinanceiro})
                OR EXISTS (SELECT 1 FROM VENTIPODOCUMENTOITEMFINANCEIRO WHERE IDFINITEMFINANCEIRO = {idItemFinanceiro})
            THEN 1 ELSE 0 END AS Value
            """).ToListAsync(cancellationToken)).FirstOrDefault() == 1;

    public async Task<string?> ObterRotuloEnumeradoAsync(int idEnumerado, CancellationToken cancellationToken = default)
        => (await readContext.Database.SqlQuery<string>($"""
            SELECT DESCRICAO AS Value FROM GLOTIPOENUMERADO WHERE IDGLOTIPOENUMERADO = {idEnumerado}
            """).ToListAsync(cancellationToken)).FirstOrDefault();
}
