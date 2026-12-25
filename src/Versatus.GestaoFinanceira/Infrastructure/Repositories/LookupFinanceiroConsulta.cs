using Microsoft.EntityFrameworkCore;
using Versatus.GestaoFinanceira.Domain.DTOs;
using Versatus.GestaoFinanceira.Domain.Repositories;

namespace Versatus.GestaoFinanceira.Infrastructure.Repositories;

// Origem: lookups do FCaixaBanco.cs (lookupAgencia, gridFormEditorUsuario,
// lookupEditInstituicaoFinanceiraSPED, lookupEditPlanoContabil, lookupEditContaVinculada).
// Tabelas (só leitura): GLOAGENCIA, GLOBANCO, GLOUSUARIO, GLOINSTITUICAOFINANCEIRA, GLOENTIDADE,
// CONPLANOCONTABIL, FINCAIXABANCO, FINCONTABANCARIA — colunas conferidas via INFORMATION_SCHEMA
// (2026-09-27). SQL direto na ReadConnection: MOD-02/contábil ainda não expõem essas consultas
// (DÚVIDA-CB5). Referência cross-módulo só por int (Artigo VIII.1).
public class LookupFinanceiroConsulta(GestaoFinanceiraReadDbContext readContext) : ILookupFinanceiroConsulta
{
    // GLOENTIDADE.IDFISICAJURIDICA — 3 = Jurídica (DEC-007).
    private const int IdPessoaJuridica = 3;

    // Projeto.Geral.Enumerado.SinteticoAnalitico.Analitico (tipoenumerado.cs:225).
    private const int IdAnalitico = 34;

    // Projeto.Geral.Enumerado.TipoContaBancaria.ContaCorrente.
    private const int IdContaCorrente = 1479;

    public Task<IReadOnlyList<ItemLookupDto>> ListarAgenciasAsync(string? texto, CancellationToken cancellationToken = default)
    {
        var termo = Termo(texto);
        return ListarAsync(readContext.Database.SqlQuery<ItemLookupDto>($"""
            SELECT TOP ({ILookupFinanceiroConsulta.LimiteItens}) A.IDGLOAGENCIA AS Id,
                   A.NUMERO + ' - ' + A.DESCRICAO + ' (' + B.DESCRICAO + ')' AS Descricao
            FROM GLOAGENCIA A
            INNER JOIN GLOBANCO B ON B.IDGLOBANCO = A.IDGLOBANCO
            WHERE {termo} = '' OR A.NUMERO LIKE '%' + {termo} + '%' OR A.DESCRICAO LIKE '%' + {termo} + '%'
               OR B.DESCRICAO LIKE '%' + {termo} + '%' OR CAST(A.IDGLOAGENCIA AS varchar(12)) = {termo}
            ORDER BY B.DESCRICAO, A.NUMERO
            """), cancellationToken);
    }

    public Task<IReadOnlyList<ItemLookupDto>> ListarUsuariosAsync(string? texto, CancellationToken cancellationToken = default)
    {
        var termo = Termo(texto);
        return ListarAsync(readContext.Database.SqlQuery<ItemLookupDto>($"""
            SELECT TOP ({ILookupFinanceiroConsulta.LimiteItens}) U.IDGLOUSUARIO AS Id, U.NOME AS Descricao
            FROM GLOUSUARIO U
            WHERE {termo} = '' OR U.NOME LIKE '%' + {termo} + '%' OR CAST(U.IDGLOUSUARIO AS varchar(12)) = {termo}
            ORDER BY U.NOME
            """), cancellationToken);
    }

    public Task<IReadOnlyList<ItemLookupDto>> ListarInstituicoesFinanceirasAsync(string? texto, CancellationToken cancellationToken = default)
    {
        var termo = Termo(texto);
        return ListarAsync(readContext.Database.SqlQuery<ItemLookupDto>($"""
            SELECT TOP ({ILookupFinanceiroConsulta.LimiteItens}) I.IDGLOINSTITUICAOFINANCEIRA AS Id,
                   I.NOMERESUMIDO + ' - ' + E.NOME AS Descricao
            FROM GLOINSTITUICAOFINANCEIRA I
            INNER JOIN GLOENTIDADE E ON E.IDGLOENTIDADE = I.IDGLOINSTITUICAOFINANCEIRA
            WHERE E.IDFISICAJURIDICA = {IdPessoaJuridica}
              AND ({termo} = '' OR I.NOMERESUMIDO LIKE '%' + {termo} + '%' OR E.NOME LIKE '%' + {termo} + '%'
                   OR CAST(I.IDGLOINSTITUICAOFINANCEIRA AS varchar(12)) = {termo})
            ORDER BY I.NOMERESUMIDO
            """), cancellationToken);
    }

    public Task<IReadOnlyList<ItemLookupDto>> ListarPlanosContabeisAsync(int idFilial, string? texto, CancellationToken cancellationToken = default)
    {
        var termo = Termo(texto);
        return ListarAsync(readContext.Database.SqlQuery<ItemLookupDto>($"""
            SELECT TOP ({ILookupFinanceiroConsulta.LimiteItens}) P.IDCONPLANOCONTABIL AS Id, ISNULL(P.DESCRICAO, '') AS Descricao
            FROM CONPLANOCONTABIL P
            WHERE P.IDGLOFILIAL = {idFilial} AND P.IDTIPO = {IdAnalitico}
              AND ({termo} = '' OR P.DESCRICAO LIKE '%' + {termo} + '%' OR CAST(P.IDCONPLANOCONTABIL AS varchar(12)) = {termo})
            ORDER BY P.DESCRICAO
            """), cancellationToken);
    }

    public Task<IReadOnlyList<ItemLookupDto>> ListarContasCorrentesAsync(int idFilial, string? texto, CancellationToken cancellationToken = default)
    {
        var termo = Termo(texto);
        return ListarAsync(readContext.Database.SqlQuery<ItemLookupDto>($"""
            SELECT TOP ({ILookupFinanceiroConsulta.LimiteItens}) C.IDFINCAIXABANCO AS Id,
                   CAST(C.IDFINCAIXABANCO AS varchar(12)) + ' - ' + C.DESCRICAO AS Descricao
            FROM FINCAIXABANCO C
            INNER JOIN FINCONTABANCARIA B ON B.IDFINCAIXABANCO = C.IDFINCAIXABANCO AND B.IDGLOFILIAL = C.IDGLOFILIAL
            WHERE C.IDGLOFILIAL = {idFilial} AND B.IDTIPOCONTABANCARIA = {IdContaCorrente}
              AND ({termo} = '' OR C.DESCRICAO LIKE '%' + {termo} + '%' OR CAST(C.IDFINCAIXABANCO AS varchar(12)) = {termo})
            ORDER BY C.IDFINCAIXABANCO
            """), cancellationToken);
    }

    // ---- Tela do documento (E4-T09a0) — origem: lookups do FDocumento.cs. Tabelas do MOD-02 (só leitura),
    // colunas conferidas via INFORMATION_SCHEMA (2026-12-25). Sem filtro de Ativo, como as listas do E3.

    public Task<IReadOnlyList<ItemLookupDto>> ListarOperacoesAsync(int idTipoOperacao, string? texto, CancellationToken cancellationToken = default)
    {
        var termo = Termo(texto);
        return ListarAsync(readContext.Database.SqlQuery<ItemLookupDto>($"""
            SELECT TOP ({ILookupFinanceiroConsulta.LimiteItens}) O.IDGLOOPERACAO AS Id, O.DESCRICAO AS Descricao
            FROM GLOOPERACAO O
            WHERE O.IDGLOTIPOOPERACAO = {idTipoOperacao}
              AND ({termo} = '' OR O.DESCRICAO LIKE '%' + {termo} + '%' OR CAST(O.IDGLOOPERACAO AS varchar(12)) = {termo})
            ORDER BY O.DESCRICAO
            """), cancellationToken);
    }

    public Task<IReadOnlyList<ItemLookupDto>> ListarTiposDocumentoAsync(IReadOnlyCollection<int> idsDisponibilidade, string? texto,
        CancellationToken cancellationToken = default)
    {
        var termo = Termo(texto);
        // Lista ",466,468," — o SQL Server 2008 não tem STRING_SPLIT; o valor vai como parâmetro.
        var disponibilidades = "," + string.Join(",", idsDisponibilidade) + ",";
        return ListarAsync(readContext.Database.SqlQuery<ItemLookupDto>($"""
            SELECT TOP ({ILookupFinanceiroConsulta.LimiteItens}) T.IDGLOTIPODOCUMENTO AS Id, T.DESCRICAO AS Descricao
            FROM GLOTIPODOCUMENTO T
            WHERE CHARINDEX(',' + CAST(T.IDDISPONIBILIDADE AS varchar(12)) + ',', {disponibilidades}) > 0
              AND ({termo} = '' OR T.DESCRICAO LIKE '%' + {termo} + '%' OR T.SIGLADOCUMENTO LIKE '%' + {termo} + '%'
                   OR CAST(T.IDGLOTIPODOCUMENTO AS varchar(12)) = {termo})
            ORDER BY T.DESCRICAO
            """), cancellationToken);
    }

    public Task<IReadOnlyList<ItemLookupDto>> ListarPortadoresAsync(int idFilial, string? texto, CancellationToken cancellationToken = default)
    {
        var termo = Termo(texto);
        return ListarAsync(readContext.Database.SqlQuery<ItemLookupDto>($"""
            SELECT TOP ({ILookupFinanceiroConsulta.LimiteItens}) P.IDGLOPORTADOR AS Id, P.NOME AS Descricao
            FROM GLOPORTADOR P
            WHERE P.IDGLOFILIAL = {idFilial}
              AND ({termo} = '' OR P.NOME LIKE '%' + {termo} + '%' OR CAST(P.IDGLOPORTADOR AS varchar(12)) = {termo})
            ORDER BY P.NOME
            """), cancellationToken);
    }

    public Task<IReadOnlyList<ItemLookupDto>> ListarIndicesEconomicosAsync(string? texto, CancellationToken cancellationToken = default)
    {
        var termo = Termo(texto);
        return ListarAsync(readContext.Database.SqlQuery<ItemLookupDto>($"""
            SELECT TOP ({ILookupFinanceiroConsulta.LimiteItens}) I.IDGLOINDICEECONOMICO AS Id, I.DESCRICAO AS Descricao
            FROM GLOINDICEECONOMICO I
            WHERE {termo} = '' OR I.DESCRICAO LIKE '%' + {termo} + '%' OR I.SIGLA LIKE '%' + {termo} + '%'
               OR CAST(I.IDGLOINDICEECONOMICO AS varchar(12)) = {termo}
            ORDER BY I.DESCRICAO
            """), cancellationToken);
    }

    public Task<IReadOnlyList<ItemLookupDto>> ListarItensFinanceirosAsync(string? texto, CancellationToken cancellationToken = default)
    {
        var termo = Termo(texto);
        return ListarAsync(readContext.Database.SqlQuery<ItemLookupDto>($"""
            SELECT TOP ({ILookupFinanceiroConsulta.LimiteItens}) I.IDFINITEMFINANCEIRO AS Id, I.DESCRICAO AS Descricao
            FROM FINITEMFINANCEIRO I
            WHERE {termo} = '' OR I.DESCRICAO LIKE '%' + {termo} + '%' OR CAST(I.IDFINITEMFINANCEIRO AS varchar(12)) = {termo}
            ORDER BY I.DESCRICAO
            """), cancellationToken);
    }

    public Task<IReadOnlyList<ItemLookupDto>> ListarTributosAsync(string? texto, CancellationToken cancellationToken = default)
    {
        var termo = Termo(texto);
        return ListarAsync(readContext.Database.SqlQuery<ItemLookupDto>($"""
            SELECT TOP ({ILookupFinanceiroConsulta.LimiteItens}) T.IDGLOTRIBUTO AS Id, T.DESCRICAO AS Descricao
            FROM GLOTRIBUTO T
            WHERE {termo} = '' OR T.DESCRICAO LIKE '%' + {termo} + '%' OR CAST(T.IDGLOTRIBUTO AS varchar(12)) = {termo}
            ORDER BY T.DESCRICAO
            """), cancellationToken);
    }

    public Task<IReadOnlyList<ItemLookupDto>> ListarComissionadosAsync(int idFilial, string? texto, CancellationToken cancellationToken = default)
    {
        var termo = Termo(texto);
        return ListarAsync(readContext.Database.SqlQuery<ItemLookupDto>($"""
            SELECT TOP ({ILookupFinanceiroConsulta.LimiteItens}) C.IDGLOCOMISSIONADO AS Id, C.NOMECOMERCIAL AS Descricao
            FROM GLOCOMISSIONADO C
            WHERE C.IDGLOFILIAL = {idFilial}
              AND ({termo} = '' OR C.NOMECOMERCIAL LIKE '%' + {termo} + '%' OR CAST(C.IDGLOCOMISSIONADO AS varchar(12)) = {termo})
            ORDER BY C.NOMECOMERCIAL
            """), cancellationToken);
    }

    public Task<IReadOnlyList<ItemLookupDto>> ListarBandeirasCartaoAsync(string? texto, CancellationToken cancellationToken = default)
    {
        var termo = Termo(texto);
        return ListarAsync(readContext.Database.SqlQuery<ItemLookupDto>($"""
            SELECT TOP ({ILookupFinanceiroConsulta.LimiteItens}) B.IDGLOBANDEIRACARTAO AS Id, B.DESCRICAO AS Descricao
            FROM GLOBANDEIRACARTAO B
            WHERE {termo} = '' OR B.DESCRICAO LIKE '%' + {termo} + '%' OR CAST(B.IDGLOBANDEIRACARTAO AS varchar(12)) = {termo}
            ORDER BY B.DESCRICAO
            """), cancellationToken);
    }

    // ---- Nomes da grade de documentos (E4-T09a1, DÚVIDA-FD1 aprovada em 2026-12-25): só os ids da página.

    public Task<IReadOnlyList<ItemLookupDto>> ObterNomesEntidadesAsync(IReadOnlyCollection<int> ids,
        CancellationToken cancellationToken = default)
    {
        var lista = Lista(ids);
        return ListarAsync(readContext.Database.SqlQuery<ItemLookupDto>($"""
            SELECT E.IDGLOENTIDADE AS Id, E.NOME AS Descricao
            FROM GLOENTIDADE E
            WHERE CHARINDEX(',' + CAST(E.IDGLOENTIDADE AS varchar(12)) + ',', {lista}) > 0
            """), cancellationToken);
    }

    public Task<IReadOnlyList<ItemLookupDto>> ObterDescricoesOperacoesAsync(IReadOnlyCollection<int> ids,
        CancellationToken cancellationToken = default)
    {
        var lista = Lista(ids);
        return ListarAsync(readContext.Database.SqlQuery<ItemLookupDto>($"""
            SELECT O.IDGLOOPERACAO AS Id, O.DESCRICAO AS Descricao
            FROM GLOOPERACAO O
            WHERE CHARINDEX(',' + CAST(O.IDGLOOPERACAO AS varchar(12)) + ',', {lista}) > 0
            """), cancellationToken);
    }

    public Task<IReadOnlyList<ItemLookupDto>> ObterSiglasTiposDocumentoAsync(IReadOnlyCollection<int> ids,
        CancellationToken cancellationToken = default)
    {
        var lista = Lista(ids);
        return ListarAsync(readContext.Database.SqlQuery<ItemLookupDto>($"""
            SELECT T.IDGLOTIPODOCUMENTO AS Id, T.SIGLADOCUMENTO AS Descricao
            FROM GLOTIPODOCUMENTO T
            WHERE CHARINDEX(',' + CAST(T.IDGLOTIPODOCUMENTO AS varchar(12)) + ',', {lista}) > 0
            """), cancellationToken);
    }

    // Lista ",1,2," — o SQL Server 2008 não tem STRING_SPLIT; o valor vai como parâmetro.
    private static string Lista(IReadOnlyCollection<int> ids) => "," + string.Join(",", ids) + ",";

    private static string Termo(string? texto) => texto?.Trim() ?? string.Empty;

    private static async Task<IReadOnlyList<ItemLookupDto>> ListarAsync(IQueryable<ItemLookupDto> consulta, CancellationToken cancellationToken)
        => await consulta.ToListAsync(cancellationToken);
}
