using Microsoft.EntityFrameworkCore;
using Versatus.AcessoGlobal.Domain.DTOs;
using Versatus.AcessoGlobal.Domain.Entities;
using Versatus.AcessoGlobal.Domain.Repositories;
using Versatus.AcessoGlobal.Infrastructure;
using Versatus.Framework.Context;
using Versatus.Framework.Sequences;
using Versatus.Framework.Validation;
using Versatus.SharedKernel.Enums;

namespace Versatus.AcessoGlobal.Domain.Services;

public interface IClienteSpcService
{
    Task<ClienteSpcDadosDto?> ObterAsync(int idCliente, CancellationToken ct = default);
    Task<ClienteSpcSugestaoDto?> SugerirAsync(int idCliente, int? tipo, CancellationToken ct = default);
    Task<Result<int>> IncluirAsync(SalvarClienteSpcDto dto, CancellationToken ct = default);
}

// Origem: servidor/objeto de negócio/acesso.global/ClienteSPC.cs (Validate, OnBeforeExecutarPersistir,
// AtualizarSituacaoCliente, GetSituacaoClienteSPC, SetarDefault) e a tela FClienteSPC.cs (rotina 162).
// Spec: docs/spec_entidade_cliente_parte4.md v1.0 (CL4-D1..D6).
public class ClienteSpcService : IClienteSpcService
{
    public const string SequencialNome = "ClienteSPC";

    // Regra 19 — grupos do GLOTIPOENUMERADO (mesmos códigos dos enums)
    public const int GrupoTipoSpc = 565;
    public const int GrupoMeioSpc = 569;
    public const int GrupoSituacaoSpc = 891;

    // Regra 21 — parâmetros lidos (nível Empresa)
    public const string ParConceitoBaixado = "ConceitoBaixadoClienteSPC";
    public const string ParDiasBloqueio = DataBloqueio.NomeParametro; // DiasBloqueioDocumentos

    /// <summary>ClienteSPC.Validate: prefixo do erro da trava de data (VAL-SPC-02).</summary>
    public const string MsgPrefixoErro = "Erro cliente SPC :\r\n{0}";
    /// <summary>ValidarDataBloqueio("movimento", ...).</summary>
    public const string RotuloData = "movimento";
    /// <summary>FClienteSPC idioma item 1 (VAL-SPC-01).</summary>
    public const string MsgClienteObrigatorio = "Deve ser informado um cliente";
    /// <summary>CL4-D3: no legado faltar o tipo era erro de banco.</summary>
    public const string MsgTipoObrigatorio = "Deve ser informado o tipo do lançamento.";
    public const string MsgClienteNaoCadastrado = "O cliente informado não está cadastrado.";
    /// <summary>CL4-D5 (RV-61): o legado não apaga o SPC e a exclusão falhava na FK.</summary>
    public const string MsgExclusaoComSpc = "O cliente possui lançamentos no SPC e não pode ser excluído.";

    private readonly AcessoGlobalDbContext _context;
    private readonly IParametroRepository _parametros;
    private readonly IContextoExecucao _contexto;
    private readonly IGeradorSequencial _gerador;

    public ClienteSpcService(AcessoGlobalDbContext context, IParametroRepository parametros, IContextoExecucao contexto,
        IGeradorSequencial gerador)
    {
        _context = context;
        _parametros = parametros;
        _contexto = contexto;
        _gerador = gerador;
    }

    /// <summary>Data do sistema (AmbienteServidorGlobal.DataSistema / HoraSistema). Virtual para os testes.</summary>
    protected virtual DateTime Agora() => DateTime.Now;

    private async Task<string?> ParametroAsync(string chave, CancellationToken ct)
    {
        try
        {
            return await _parametros.GetParametroValorAsync(chave, _contexto.IdEmpresa, _contexto.IdFilial, ct);
        }
        catch (NotSupportedException)
        {
            return null;
        }
    }

    /// <summary>OP-SPC-06/07: conceito atual, situação e histórico (data mais nova primeiro).</summary>
    public async Task<ClienteSpcDadosDto?> ObterAsync(int idCliente, CancellationToken ct = default)
    {
        var c = await (from cli in _context.Clientes.AsNoTracking()
                       join e in _context.Entidades.AsNoTracking() on cli.IdCliente equals e.IdEntidade
                       where cli.IdCliente == idCliente
                       select new { cli.IdCliente, e.Nome, cli.IdClienteConceito, cli.SituacaoSPC }).FirstOrDefaultAsync(ct);
        if (c == null) return null;

        string? conceito = null;
        if (c.IdClienteConceito is int idConceito)
            conceito = await _context.ClientesConceito.AsNoTracking().Where(x => x.IdClienteConceito == idConceito)
                .Select(x => x.Descricao).FirstOrDefaultAsync(ct);

        // Só as colunas usadas do usuário (a entidade Usuario tem colunas que o banco do legado não tem, RV-25).
        var historico = await (from s in _context.ClientesSpc.AsNoTracking()
                               join u in _context.Usuarios.AsNoTracking() on s.IdUsuario equals u.IdUsuario into us
                               from u in us.DefaultIfEmpty()
                               where s.IdCliente == idCliente
                               select new { s.IdClienteSpc, s.TipoSpc, s.Data, s.MeioSpc, s.Observacao, s.IdUsuario, Nome = u != null ? u.Nome : null })
            .ToListAsync(ct);

        var linhas = historico
            .OrderByDescending(h => h.Data).ThenByDescending(h => h.IdClienteSpc)
            .Select(h => new ClienteSpcHistoricoDto(h.IdClienteSpc, (int)h.TipoSpc, h.Data, (int)h.MeioSpc, h.Observacao,
                $"{h.IdUsuario} - {h.Nome}"))
            .ToList();
        return new ClienteSpcDadosDto(c.IdCliente, c.Nome, c.IdClienteConceito, conceito, (int)c.SituacaoSPC, linhas);
    }

    /// <summary>OP-SPC-01/02 (construtor e SetarDefault): data de hoje, meio Manual, sem restrição; conceito só na Baixa.</summary>
    public async Task<ClienteSpcSugestaoDto?> SugerirAsync(int idCliente, int? tipo, CancellationToken ct = default)
    {
        var cliente = await _context.Clientes.AsNoTracking().FirstOrDefaultAsync(c => c.IdCliente == idCliente, ct);
        if (cliente == null) return null;
        int? conceito = tipo == (int)TipoLancamentoSpc.Baixa ? await ConceitoDaBaixaAsync(cliente, ct) : null;
        return new ClienteSpcSugestaoDto(Agora().Date, (int)FormaLancamentoSpc.Manual, false, conceito);
    }

    /// <summary>SetarDefault: o conceito do parâmetro; sem valor, o conceito atual do cliente.</summary>
    private async Task<int?> ConceitoDaBaixaAsync(Cliente cliente, CancellationToken ct)
    {
        var par = await ParametroAsync(ParConceitoBaixado, ct);
        return int.TryParse(par?.Trim(), out var id) && id > 0 ? id : cliente.IdClienteConceito;
    }

    /// <summary>GetSituacaoClienteSPC.</summary>
    public static SituacaoClienteSPC Situacao(TipoLancamentoSpc tipo, bool restricao) => tipo switch
    {
        TipoLancamentoSpc.Registro => SituacaoClienteSPC.Negativado,
        TipoLancamentoSpc.Consulta when restricao => SituacaoClienteSPC.Restricao,
        _ => SituacaoClienteSPC.Normal,
    };

    /// <summary>
    /// Grava o lançamento e, na mesma transação, a situação do cliente e o conceito da Baixa (OP-SPC-04/05).
    /// </summary>
    public async Task<Result<int>> IncluirAsync(SalvarClienteSpcDto dto, CancellationToken ct = default)
    {
        if (dto.IdCliente <= 0)
            return Result<int>.Fail(new ValidationError("IdCliente", MsgClienteObrigatorio));
        var cliente = await _context.Clientes.FirstOrDefaultAsync(c => c.IdCliente == dto.IdCliente, ct);
        if (cliente == null)
            return Result<int>.Fail(new ValidationError("IdCliente", MsgClienteNaoCadastrado));
        if (dto.TipoSpc is not int codigo || !Enum.IsDefined(typeof(TipoLancamentoSpc), codigo))
            return Result<int>.Fail(new ValidationError("TipoSpc", MsgTipoObrigatorio)); // VAL-SPC-03, CL4-D3
        var tipo = (TipoLancamentoSpc)codigo;

        // CL4-D2: a restrição só vale na Consulta e o conceito só na Baixa (SetarDefault zera os dois).
        var restricao = tipo == TipoLancamentoSpc.Consulta && dto.Restricao;
        int? conceito = tipo == TipoLancamentoSpc.Baixa ? dto.IdConceito : null;
        if (conceito is int idConceito && !await _context.ClientesConceito.AnyAsync(x => x.IdClienteConceito == idConceito, ct))
            return Result<int>.Fail(new ValidationError("IdConceito", CadastroRegras.MsgNaoCadastrado("Conceito")));

        // VAL-SPC-02 (Validate): a data é a do sistema, pela trava de data antiga.
        var agora = Agora();
        var data = agora.Date;
        int.TryParse((await ParametroAsync(ParDiasBloqueio, ct))?.Trim(), out var dias);
        if (DataBloqueio.Validar(RotuloData, data, agora.Date, dias) is { } msg)
            return Result<int>.Fail(new ValidationError("Data", string.Format(MsgPrefixoErro, msg)));

        var spc = new ClienteSpc
        {
            IdClienteSpc = await _gerador.ProximoAsync(SequencialNome, SequencialTipo.Geral, ct),
            IdCliente = cliente.IdCliente,
            TipoSpc = tipo,
            MeioSpc = FormaLancamentoSpc.Manual,
            Data = data,
            Observacao = CadastroRegras.Opcional(dto.Observacao),
            IdUsuario = _contexto.IdUsuario, // OP-SPC-04
            Restricao = restricao,
            DataInclusao = agora.Date,
            HoraInclusao = agora, // CL4-D6
        };
        _context.ClientesSpc.Add(spc);

        // OP-SPC-05 (AtualizarSituacaoCliente)
        if (tipo == TipoLancamentoSpc.Baixa && conceito != null)
            cliente.IdClienteConceito = conceito;
        cliente.SituacaoSPC = Situacao(tipo, restricao);

        await _context.SaveChangesAsync(ct);
        return Result<int>.Ok(spc.IdClienteSpc);
    }

    /// <summary>CL4-D5 (RV-61): o motivo de não excluir o cliente, ou null.</summary>
    public static async Task<string?> MotivoNaoExcluirAsync(AcessoGlobalDbContext context, int idCliente, CancellationToken ct = default) =>
        await context.ClientesSpc.AnyAsync(s => s.IdCliente == idCliente, ct) ? MsgExclusaoComSpc : null;
}
