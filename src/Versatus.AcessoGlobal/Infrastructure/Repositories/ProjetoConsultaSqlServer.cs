using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Versatus.AcessoGlobal.Domain.DTOs;
using Versatus.AcessoGlobal.Domain.Services;

namespace Versatus.AcessoGlobal.Infrastructure.Repositories;

/// <summary>SQL parametrizado sobre GLOPROJETO (PK id + filial), no contexto de leitura.</summary>
public sealed class ProjetoConsultaSqlServer : IProjetoConsulta
{
    private const int Analitico = 34;

    private readonly AcessoGlobalReadDbContext _read;

    public ProjetoConsultaSqlServer(AcessoGlobalReadDbContext read)
    {
        _read = read;
    }

    public async Task<int?> TipoAsync(int idProjeto, int idFilial, CancellationToken ct = default)
    {
        var tipos = await _read.Database.SqlQuery<int>(
            $"SELECT IDTIPO AS Value FROM GLOPROJETO WHERE IDGLOPROJETOS = {idProjeto} AND IDGLOFILIAL = {idFilial}")
            .ToListAsync(ct);
        return tipos.Count > 0 ? tipos[0] : null;
    }

    public async Task<IReadOnlyList<CadastroLookupDto>> LookupAsync(int idFilial, string? texto, CancellationToken ct = default)
    {
        var linhas = await _read.Database.SqlQuery<LinhaProjeto>(
            $"SELECT IDGLOPROJETOS AS Id, DESCRICAO AS Descricao, EXTENSO AS Extenso, IDTIPO AS Tipo, ATIVO AS Ativo FROM GLOPROJETO WHERE IDGLOFILIAL = {idFilial}")
            .ToListAsync(ct);
        var t = texto?.Trim() ?? string.Empty;
        var temId = int.TryParse(t, out var id);
        return linhas
            .Where(l => (temId && l.Id == id) ||
                        (l.Ativo != 0 && l.Tipo == Analitico &&
                         (t.Length == 0 || l.Descricao.Contains(t, System.StringComparison.OrdinalIgnoreCase) || l.Extenso.StartsWith(t))))
            .OrderBy(l => l.Extenso)
            .Select(l => new CadastroLookupDto(l.Id.ToString(), $"{l.Extenso} - {l.Descricao}"))
            .ToList();
    }

    public sealed class LinhaProjeto
    {
        public int Id { get; set; }
        public string Descricao { get; set; } = string.Empty;
        public string Extenso { get; set; } = string.Empty;
        public int Tipo { get; set; }
        public short Ativo { get; set; }
    }
}
