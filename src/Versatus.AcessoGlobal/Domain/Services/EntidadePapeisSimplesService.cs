using Microsoft.EntityFrameworkCore;
using Versatus.AcessoGlobal.Domain.DTOs;
using Versatus.AcessoGlobal.Domain.Entities;
using Versatus.AcessoGlobal.Domain.Repositories;
using Versatus.AcessoGlobal.Infrastructure;
using Versatus.Framework.Context;
using Versatus.Framework.Validation;

namespace Versatus.AcessoGlobal.Domain.Services;

/// <summary>
/// Papéis Prospecto, Outro e Contador da Entidade — docs/spec_entidade_prospecto_outro_contador.md v1.0. Legado:
/// Prospecto.cs, EntidadeOutro.cs, Contador.cs e as abas do FEntidade.cs. Usa o contexto de escrita (a mesma transação
/// da Entidade, que já foi salva antes dos papéis).
/// </summary>
public partial class EntidadePapeisSimplesService
{
    /// <summary>VAL-PO-01: a mesma mensagem do cliente (SinteticoAnaliticoLanguage 1).</summary>
    public const string MsgCategoriaSintetica = EntidadeClienteService.MsgCategoriaSintetica;
    /// <summary>PC-D3: mensagem nova (no legado, erro de banco: CRC não aceita nulo).</summary>
    public const string MsgCrc = "Deve ser informado o CRC.";
    /// <summary>VAL-CT-02 (ValorInvalidoMensagem.CnpjCpfInvalido).</summary>
    public const string MsgCpfInvalido = EntidadeTelefoneContatoService.MsgCpfInvalido;
    /// <summary>PC-D6: mensagem nova (no legado, erro de FK do banco).</summary>
    public const string MsgContadorVinculadoFilial = "O contador está vinculado a filiais e não pode ser excluído.";

    public const int TamanhoCrc = 15;
    public const int TamanhoNome = 50;
    public const int TamanhoCpf = 14;

    private const int Analitico = 34;

    private readonly AcessoGlobalDbContext _context;
    private readonly IContextoExecucao _contexto;
    private readonly IParametroRepository _parametros;

    public EntidadePapeisSimplesService(AcessoGlobalDbContext context, IContextoExecucao contexto, IParametroRepository parametros)
    {
        _context = context;
        _contexto = contexto;
        _parametros = parametros;
    }

    protected virtual DateTime Agora() => DateTime.Now;

    // ── Prospecto e Outro ──

    public virtual Task<List<ValidationError>> SincronizarProspectoAsync(int idEntidade, bool marcado, SalvarPapelCategoriaDto? dto,
        CancellationToken ct = default) => SincronizarCategoriaAsync(_context.Prospectos, "Prospecto", idEntidade, marcado, dto, ct);

    public virtual Task<List<ValidationError>> SincronizarOutroAsync(int idEntidade, bool marcado, SalvarPapelCategoriaDto? dto,
        CancellationToken ct = default) => SincronizarCategoriaAsync(_context.EntidadesOutro, "Outro", idEntidade, marcado, dto, ct);

    public Task<PapelCategoriaDadosDto> ObterProspectoAsync(int idEntidade, CancellationToken ct = default) =>
        ObterCategoriaAsync(_context.Prospectos, idEntidade, ct);

    public Task<PapelCategoriaDadosDto> ObterOutroAsync(int idEntidade, CancellationToken ct = default) =>
        ObterCategoriaAsync(_context.EntidadesOutro, idEntidade, ct);

    /// <summary>OP-PO-01..03, VAL-PO-01 (PC-D2).</summary>
    private async Task<List<ValidationError>> SincronizarCategoriaAsync<T>(DbSet<T> set, string campo, int idEntidade, bool marcado,
        SalvarPapelCategoriaDto? dto, CancellationToken ct) where T : PapelComCategoria, new()
    {
        var erros = new List<ValidationError>();
        var papel = await set.FirstOrDefaultAsync(p => p.Id == idEntidade, ct);
        if (!marcado)
        {
            if (papel != null)
            {
                set.Remove(papel);
                await _context.SaveChangesAsync(ct);
            }
            return erros;
        }
        if (papel != null && dto == null)
            return erros; // PC-D2: bloco ausente não mexe no gravado

        if (dto?.IdCategoria is int idCategoria and > 0)
        {
            var tipo = await _context.Categorias.AsNoTracking().Where(c => c.IdCategoria == idCategoria)
                .Select(c => (int?)c.IdSinteticoAnalitico).FirstOrDefaultAsync(ct);
            if (tipo == null)
                erros.Add(new ValidationError($"{campo}.IdCategoria", CadastroRegras.MsgNaoCadastrado("Categoria")));
            else if (tipo != Analitico)
                erros.Add(new ValidationError($"{campo}.IdCategoria", MsgCategoriaSintetica));
        }
        if (erros.Count > 0)
            return erros;

        papel = Auditar(set, papel, idEntidade);
        if (dto != null)
        {
            papel.IdCategoria = dto.IdCategoria is > 0 ? dto.IdCategoria : null;
            papel.Ativo = dto.Ativo;
        }
        await _context.SaveChangesAsync(ct);
        return erros;
    }

    private async Task<PapelCategoriaDadosDto> ObterCategoriaAsync<T>(DbSet<T> set, int idEntidade, CancellationToken ct)
        where T : PapelComCategoria
    {
        var p = await set.AsNoTracking().FirstOrDefaultAsync(x => x.Id == idEntidade, ct);
        if (p == null)
            return new PapelCategoriaDadosDto();
        return await PreencherAsync(new PapelCategoriaDadosDto { IdCategoria = p.IdCategoria }, p, ct);
    }

    // ── Contador ──

    /// <summary>OP-CT-01..04, VAL-CT-01/02 (PC-D2..D4, PC-D6).</summary>
    public virtual async Task<List<ValidationError>> SincronizarContadorAsync(int idEntidade, bool marcado, SalvarContadorDto? dto,
        CancellationToken ct = default)
    {
        var erros = new List<ValidationError>();
        var contador = await _context.Contadores.FirstOrDefaultAsync(c => c.Id == idEntidade, ct);
        if (!marcado)
        {
            if (contador != null)
            {
                if (await MotivoNaoExcluirContadorAsync(idEntidade, ct) is { } motivo)
                {
                    erros.Add(new ValidationError("Contador", motivo));
                    return erros;
                }
                _context.Contadores.Remove(contador);
                await _context.SaveChangesAsync(ct);
            }
            return erros;
        }

        var entidade = await _context.Entidades.AsNoTracking().Where(e => e.IdEntidade == idEntidade)
            .Select(e => new { e.Nome, e.TipoPessoa }).FirstAsync(ct);
        var fisica = entidade.TipoPessoa == EntidadeTipoPessoa.Fisica;

        // PC-D2: bloco ausente não mexe no gravado — salvo a física, que sempre regrava nome e CPF (OP-CT-01).
        if (contador != null && dto == null && !fisica)
            return erros;

        var crc = Cortar(dto != null ? dto.Crc : contador?.Crc, TamanhoCrc);
        if (crc == null)
            erros.Add(new ValidationError("Contador.Crc", MsgCrc)); // VAL-CT-01, PC-D3

        string? nome, cpf;
        if (fisica)
        {
            // OP-CT-01: o nome e o CPF do contador são os da própria entidade.
            nome = entidade.Nome;
            cpf = await _context.PessoasFisicas.AsNoTracking().Where(f => f.IdEntidade == idEntidade)
                .Select(f => f.Cpf).FirstOrDefaultAsync(ct);
        }
        else
        {
            nome = dto != null ? dto.NomeContador : contador?.NomeContador;
            cpf = dto != null ? dto.CpfContador : contador?.CpfContador;
            cpf = EntidadeTelefoneContatoService.SoDigitos(cpf);
            if (!EntidadeTelefoneContatoService.CpfAceito(cpf, await AceitaCpfInvalidoAsync(ct)))
                erros.Add(new ValidationError("Contador.CpfContador", MsgCpfInvalido)); // VAL-CT-02, PC-D4
        }
        if (erros.Count > 0)
            return erros;

        contador = Auditar(_context.Contadores, contador, idEntidade);
        contador.Crc = crc!;
        contador.NomeContador = Cortar(nome, TamanhoNome);
        contador.CpfContador = Cortar(cpf, TamanhoCpf);
        if (dto != null)
            contador.Ativo = dto.Ativo;
        await _context.SaveChangesAsync(ct);
        return erros;
    }

    public async Task<ContadorDadosDto> ObterContadorAsync(int idEntidade, CancellationToken ct = default)
    {
        var c = await _context.Contadores.AsNoTracking().FirstOrDefaultAsync(x => x.Id == idEntidade, ct);
        if (c == null)
            return new ContadorDadosDto();
        return await PreencherAsync(new ContadorDadosDto { Crc = c.Crc, NomeContador = c.NomeContador, CpfContador = c.CpfContador }, c, ct);
    }

    /// <summary>OP-CT-02 (SetInfoContador): o aviso do legado, sem impedir a gravação.</summary>
    public const string AvisoJuridicaSemNomeCpf = "Para a entidade jurídica do tipo 'Contador' é aconselhável informar o nome e o CPF do contador.";

    /// <summary>PC-D5: jurídica com o papel Contador gravado sem nome ou CPF do contador → o aviso; senão null.</summary>
    public virtual async Task<string?> AvisoContadorAsync(int idEntidade, CancellationToken ct = default)
    {
        var c = await _context.Contadores.AsNoTracking().Where(x => x.Id == idEntidade)
            .Select(x => new { x.NomeContador, x.CpfContador }).FirstOrDefaultAsync(ct);
        if (c == null) return null;
        var tipo = await _context.Entidades.AsNoTracking().Where(e => e.IdEntidade == idEntidade).Select(e => e.TipoPessoa).FirstAsync(ct);
        if (tipo != EntidadeTipoPessoa.Juridica) return null;
        return string.IsNullOrEmpty(c.NomeContador) || string.IsNullOrEmpty(c.CpfContador) ? AvisoJuridicaSemNomeCpf : null;
    }

    /// <summary>Exclusão da Entidade: PC-D6 (contador ligado a filial) e IA-D5 (agência em conta bancária), ou null.</summary>
    public async Task<string?> MotivoNaoExcluirAsync(int idEntidade, CancellationToken ct = default) =>
        await MotivoNaoExcluirContadorAsync(idEntidade, ct) ?? await MotivoNaoExcluirAgenciaAsync(idEntidade, ct);

    /// <summary>PC-D6: o motivo de não excluir o contador (ligado a filial), ou null.</summary>
    public async Task<string?> MotivoNaoExcluirContadorAsync(int idEntidade, CancellationToken ct = default) =>
        await _context.Filiais.AsNoTracking().AnyAsync(f => f.IdContador == idEntidade, ct) ? MsgContadorVinculadoFilial : null;

    /// <summary>Exclusão da Entidade: tira as linhas dos papéis simples (as travas PC-D6 e IA-D5 são conferidas antes).</summary>
    public async Task ExcluirAsync(int idEntidade, CancellationToken ct = default)
    {
        _context.Prospectos.RemoveRange(await _context.Prospectos.Where(p => p.Id == idEntidade).ToListAsync(ct));
        _context.EntidadesOutro.RemoveRange(await _context.EntidadesOutro.Where(p => p.Id == idEntidade).ToListAsync(ct));
        _context.Contadores.RemoveRange(await _context.Contadores.Where(p => p.Id == idEntidade).ToListAsync(ct));
        _context.Agencias.RemoveRange(await _context.Agencias.Where(p => p.Id == idEntidade).ToListAsync(ct));
        _context.IntermediadoresFilial.RemoveRange(await _context.IntermediadoresFilial.Where(f => f.IdIntermediadorComercial == idEntidade).ToListAsync(ct));
        await _context.SaveChangesAsync(ct);
        _context.Intermediadores.RemoveRange(await _context.Intermediadores.Where(p => p.Id == idEntidade).ToListAsync(ct));
        await _context.SaveChangesAsync(ct);
    }

    // ── Comum ──

    /// <summary>OP-PO-01/02, OP-CT-03: inclusão (Ativo = 1 e auditoria de inclusão) ou auditoria de alteração.</summary>
    private T Auditar<T>(DbSet<T> set, T? papel, int idEntidade) where T : PapelAuditado, new()
    {
        var agora = Agora();
        if (papel == null)
        {
            papel = new T { Id = idEntidade, IdUsuarioInclusao = _contexto.IdUsuario, DataInclusao = agora.Date, HoraInclusao = agora };
            set.Add(papel);
        }
        else
        {
            papel.IdUsuarioAlteracao = _contexto.IdUsuario;
            papel.DataAlteracao = agora.Date;
            papel.HoraAlteracao = agora;
        }
        return papel;
    }

    private async Task<TDto> PreencherAsync<TDto>(TDto dto, PapelAuditado p, CancellationToken ct) where TDto : PapelAuditadoDadosDto =>
        dto with
        {
            Existe = true,
            Ativo = p.Ativo,
            UsuarioInclusao = await UsuarioAsync(p.IdUsuarioInclusao, ct),
            DataInclusao = p.DataInclusao,
            HoraInclusao = p.HoraInclusao,
            UsuarioAlteracao = await UsuarioAsync(p.IdUsuarioAlteracao, ct),
            DataAlteracao = p.DataAlteracao,
            HoraAlteracao = p.HoraAlteracao,
        };

    private async Task<string?> UsuarioAsync(int? id, CancellationToken ct)
    {
        if (id is not int i)
            return null;
        // Projeção só de id e nome (RV-25: o banco atual não tem GLOUSUARIO.TemaModo).
        var nome = await _context.Usuarios.AsNoTracking().Where(u => u.IdUsuario == i).Select(u => u.Nome).FirstOrDefaultAsync(ct);
        return nome == null ? i.ToString() : $"{i} - {nome}";
    }

    /// <summary>PAR-03 (AceitaCnpjCpfInvalido): o banco grava "True"/"False"; sem valor = desligado.</summary>
    private async Task<bool> AceitaCpfInvalidoAsync(CancellationToken ct) =>
        EntidadeClienteService.LerBool(await _parametros.GetParametroValorAsync(EntidadeTelefoneContatoService.ParAceitaCnpjCpfInvalido, ct));

    private static string? Cortar(string? valor, int tamanho)
    {
        var v = valor?.Trim();
        if (string.IsNullOrEmpty(v)) return null;
        return v.Length > tamanho ? v[..tamanho] : v;
    }
}
