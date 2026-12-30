using Microsoft.EntityFrameworkCore;
using Versatus.AcessoGlobal.Domain.DTOs;
using Versatus.AcessoGlobal.Domain.Entities;
using Versatus.AcessoGlobal.Domain.Repositories;
using Versatus.AcessoGlobal.Infrastructure;
using Versatus.Framework.Context;
using Versatus.Framework.Validation;

namespace Versatus.AcessoGlobal.Domain.Services;

/// <summary>
/// Regras dos CNAEs da jurídica e das empresas vinculadas da Entidade — docs/spec_entidade_cnaes_empresas.md v1.0.
/// Legado: EntidadeJuridicaCnae.cs, EntidadeJuridicaCnaeLista.cs, EntidadeJuridica.ValidarCnae, EntidadeEmpresa.cs,
/// Empresa.ValidarEmpresa, Entidade.Validate / PersistirEntidadeEmpresa / RetornarListaEmpresa e
/// FEntidade.ValidarExclusaoEmpresa.
/// </summary>
public class EntidadeCnaeEmpresaService
{
    // ── Mensagens do legado, copiadas como estão ──
    public const string MsgCnaeRepetido = "Este CNAE já foi informado."; // VAL-CN-01
    public const string MsgCnaeSemPrincipal = "Deve ser MARCADO um CNAE como PRINCIPAL."; // VAL-CN-02
    public const string MsgCnaeVariosPrincipais = "Deve ser marcado SOMENTE um CNAE como PRINCIPAL."; // VAL-CN-03
    public const string MsgSemEmpresa = "Deve ser informado a empresa para a entidade cadastrada."; // VAL-EE-01 (texto 7)
    public const string MsgEmpresaRepetida = "Esta empresa já foi informada."; // VAL-EE-04
    public const string MsgTrocarEmpresa = "NÃO é permitido alterar empresa após ter sido salvo."; // VAL-EE-05
    public const string MsgExcluirEmpresa = "O usuário logado '{0}' não tem permissão para excluir a empresa '{1}' selecionada. Verifique."; // VAL-EE-06 (texto 5)

    // ── Mensagens novas (ED-D2) ──
    public const string MsgEmpresaOutroGrupo = "A empresa informada não pertence ao grupo da empresa logada."; // VAL-EE-02
    public const string MsgEmpresaSemAcesso = "O usuário logado não tem acesso à empresa informada."; // VAL-EE-03
    public const string MsgEmpresaNaoInformada = "Deve ser informada a empresa."; // linha sem empresa

    /// <summary>PAR-18 (Regra 21): parâmetro de Sistema.</summary>
    public const string ParDisponibilizaEntidadeEmpresa = "DisponibilizaEntidadeEmpresa";

    private readonly AcessoGlobalReadDbContext _read;
    private readonly IParametroRepository _parametros;
    private readonly IEntidadeEmpresaAcesso _acesso;
    private readonly IContextoExecucao _contexto;

    public EntidadeCnaeEmpresaService(AcessoGlobalReadDbContext read, IParametroRepository parametros,
        IEntidadeEmpresaAcesso acesso, IContextoExecucao contexto)
    {
        _read = read;
        _parametros = parametros;
        _acesso = acesso;
        _contexto = contexto;
    }

    // ── Conversões ──

    public static EntidadeJuridicaCnae ParaEntidade(int idEntidade, SalvarEntidadeCnaeDto d) => new()
    {
        IdEntidadeJuridicaCnae = d.IdEntidadeJuridicaCnae ?? 0,
        IdEntidade = idEntidade,
        IdCnae = d.IdCnae ?? 0,
        CnaePrincipal = d.CnaePrincipal,
    };

    public static SalvarEntidadeCnaeDto ParaDto(EntidadeJuridicaCnae c) => new()
    {
        IdEntidadeJuridicaCnae = c.IdEntidadeJuridicaCnae, IdCnae = c.IdCnae, CnaePrincipal = c.CnaePrincipal,
    };

    public static SalvarEntidadeEmpresaDto ParaDto(EntidadeEmpresa e) => new() { IdEmpresa = e.IdEmpresa, Ativo = e.Ativo };

    // ── CNAEs ──

    /// <summary>VAL-CN-01..03 (e o CNAE obrigatório na linha).</summary>
    public static List<ValidationError> ValidarCnaes(IReadOnlyList<EntidadeJuridicaCnae> cnaes)
    {
        var erros = new List<ValidationError>();
        if (cnaes.Count == 0) return erros;
        if (cnaes.Any(c => c.IdCnae <= 0))
            erros.Add(new ValidationError("Cnaes", CadastroRegras.MsgObrigatorio("CNAE")));
        if (cnaes.Where(c => c.IdCnae > 0).GroupBy(c => c.IdCnae).Any(g => g.Count() > 1))
            erros.Add(new ValidationError("Cnaes", MsgCnaeRepetido));
        var principais = cnaes.Count(c => c.CnaePrincipal);
        if (principais == 0) erros.Add(new ValidationError("Cnaes", MsgCnaeSemPrincipal));
        else if (principais > 1) erros.Add(new ValidationError("Cnaes", MsgCnaeVariosPrincipais));
        return erros;
    }

    /// <summary>VAL-CN-01..03 e os CNAEs existentes no cadastro.</summary>
    public async Task<List<ValidationError>> ValidarCnaesAsync(IReadOnlyList<EntidadeJuridicaCnae> cnaes, CancellationToken ct = default)
    {
        var erros = ValidarCnaes(cnaes);
        var ids = cnaes.Where(c => c.IdCnae > 0).Select(c => c.IdCnae).Distinct().ToList();
        if (ids.Count == 0) return erros;
        var existentes = await _read.Cnaes.AsNoTracking().Where(c => ids.Contains(c.IdCnae)).Select(c => c.IdCnae).ToListAsync(ct);
        if (ids.Except(existentes).Any())
            erros.Add(new ValidationError("Cnaes", CadastroRegras.MsgNaoCadastrado("CNAE")));
        return erros;
    }

    /// <summary>OP-CN-03: o CNAE principal vai para GLOENTIDADEJURIDICA.IDGLOCNAEPRINCIPAL; sem CNAEs, NULL.</summary>
    public static int? CnaePrincipal(IReadOnlyList<EntidadeJuridicaCnae> cnaes) =>
        cnaes.FirstOrDefault(c => c.CnaePrincipal)?.IdCnae;

    // ── Empresas ──

    public async Task<bool> DisponibilizaEntidadeEmpresaAsync(CancellationToken ct = default)
    {
        var v = await _parametros.GetParametroValorAsync(ParDisponibilizaEntidadeEmpresa, ct);
        return string.Equals(v, "true", StringComparison.OrdinalIgnoreCase) || v == "1";
    }

    /// <summary>
    /// OP-EE-01: vínculos da inclusão — a empresa logada e, com DisponibilizaEntidadeEmpresa ligado, as outras empresas
    /// ativas do grupo a que o usuário tem acesso. Ativo, com usuário/data/hora de inclusão.
    /// </summary>
    public async Task<List<EntidadeEmpresa>> EmpresasDaInclusaoAsync(int idEntidade, CancellationToken ct = default)
    {
        var agora = DateTime.Now;
        EntidadeEmpresa Nova(int idEmpresa) => new()
        {
            IdEmpresa = idEmpresa, IdEntidade = idEntidade, Ativo = true,
            IdUsuarioInclusao = _contexto.IdUsuario, DataInclusao = agora.Date, HoraInclusao = agora,
        };

        var lista = new List<EntidadeEmpresa> { Nova(_contexto.IdEmpresa) };
        if (!await DisponibilizaEntidadeEmpresaAsync(ct)) return lista;

        var grupo = await _acesso.GrupoDaEmpresaAsync(_contexto.IdEmpresa, ct);
        if (grupo is not int idGrupo) return lista;
        foreach (var id in await _acesso.OutrasEmpresasDoGrupoAsync(idGrupo, _contexto.IdUsuario, _contexto.IdEmpresa, ct))
            lista.Add(Nova(id));
        return lista;
    }

    /// <summary>
    /// Vínculos da alteração: com DisponibilizaEntidadeEmpresa ligado (UI-EE-02) ou sem lista, os gravados ficam; senão a
    /// lista do dto, conferida (VAL-EE-01..06). Gravado que fica mantém a auditoria; novo recebe a de inclusão; o da
    /// empresa logada recebe a de alteração (OP-EE-02).
    /// </summary>
    public async Task<(List<EntidadeEmpresa> Lista, List<int> Excluir, List<ValidationError> Erros)> EmpresasDaAlteracaoAsync(
        int idEntidade, IReadOnlyList<SalvarEntidadeEmpresaDto>? dto, IReadOnlyList<EntidadeEmpresa> gravados, CancellationToken ct = default)
    {
        var agora = DateTime.Now;
        var porEmpresa = gravados.ToDictionary(g => g.IdEmpresa);
        List<EntidadeEmpresa> lista;
        var erros = new List<ValidationError>();

        if (dto == null || await DisponibilizaEntidadeEmpresaAsync(ct))
        {
            lista = gravados.Select(Copia).ToList();
        }
        else
        {
            if (dto.Any(d => d.IdEmpresa is not > 0))
                erros.Add(new ValidationError("Empresas", MsgEmpresaNaoInformada));
            var ids = dto.Where(d => d.IdEmpresa is > 0).Select(d => d.IdEmpresa!.Value).ToList();
            if (ids.GroupBy(i => i).Any(g => g.Count() > 1)) // VAL-EE-04, conferindo todos os itens (ED-D3)
                erros.Add(new ValidationError("Empresas", MsgEmpresaRepetida));

            lista = [];
            foreach (var d in dto.Where(d => d.IdEmpresa is > 0).DistinctBy(d => d.IdEmpresa))
            {
                var e = porEmpresa.TryGetValue(d.IdEmpresa!.Value, out var g)
                    ? Copia(g)
                    : new EntidadeEmpresa
                    {
                        IdEmpresa = d.IdEmpresa!.Value, IdEntidade = idEntidade,
                        IdUsuarioInclusao = _contexto.IdUsuario, DataInclusao = agora.Date, HoraInclusao = agora,
                    };
                e.Ativo = d.Ativo;
                lista.Add(e);
            }
            if (erros.Count == 0)
                erros.AddRange(await ValidarEmpresasAsync(lista, gravados, ct));
        }

        if (erros.Count == 0 && lista.Count == 0) // VAL-EE-01
            erros.Add(new ValidationError("Empresas", MsgSemEmpresa));
        if (erros.Count > 0) return (lista, [], erros);

        foreach (var e in lista.Where(e => e.IdEmpresa == _contexto.IdEmpresa && porEmpresa.ContainsKey(e.IdEmpresa))) // OP-EE-02
        {
            e.IdUsuarioAlteracao = _contexto.IdUsuario;
            e.DataAlteracao = agora.Date;
            e.HoraAlteracao = agora;
        }
        var ficam = lista.Select(e => e.IdEmpresa).ToHashSet();
        return (lista, gravados.Select(g => g.IdEmpresa).Where(i => !ficam.Contains(i)).ToList(), []);
    }

    /// <summary>
    /// VAL-EE-02/03 para as empresas novas (Empresa.ValidarEmpresa) e VAL-EE-06 para as que saem
    /// (FEntidade.ValidarExclusaoEmpresa, conferida também no servidor — ED-D4).
    /// </summary>
    public async Task<List<ValidationError>> ValidarEmpresasAsync(IReadOnlyList<EntidadeEmpresa> lista,
        IReadOnlyList<EntidadeEmpresa> gravados, CancellationToken ct = default)
    {
        var erros = new List<ValidationError>();
        var idsGravados = gravados.Select(g => g.IdEmpresa).ToHashSet();
        var grupoLogado = await _acesso.GrupoDaEmpresaAsync(_contexto.IdEmpresa, ct);

        foreach (var nova in lista.Where(e => !idsGravados.Contains(e.IdEmpresa)))
        {
            if (await _acesso.GrupoDaEmpresaAsync(nova.IdEmpresa, ct) != grupoLogado)
            {
                erros.Add(new ValidationError("Empresas", MsgEmpresaOutroGrupo));
                return erros;
            }
            if (!await _acesso.UsuarioTemEmpresaAsync(_contexto.IdUsuario, nova.IdEmpresa, ct))
            {
                erros.Add(new ValidationError("Empresas", MsgEmpresaSemAcesso));
                return erros;
            }
        }

        var ficam = lista.Select(e => e.IdEmpresa).ToHashSet();
        foreach (var sai in idsGravados.Where(i => !ficam.Contains(i)))
        {
            if (!await _acesso.UsuarioTemEmpresaAsync(_contexto.IdUsuario, sai, ct))
            {
                erros.Add(new ValidationError("Empresas", string.Format(MsgExcluirEmpresa, _contexto.IdUsuario, sai)));
                return erros;
            }
        }
        return erros;
    }

    private static EntidadeEmpresa Copia(EntidadeEmpresa g) => new()
    {
        IdEmpresa = g.IdEmpresa, IdEntidade = g.IdEntidade, Ativo = g.Ativo,
        IdUsuarioInclusao = g.IdUsuarioInclusao, DataInclusao = g.DataInclusao, HoraInclusao = g.HoraInclusao,
        IdUsuarioAlteracao = g.IdUsuarioAlteracao, DataAlteracao = g.DataAlteracao, HoraAlteracao = g.HoraAlteracao,
    };
}
