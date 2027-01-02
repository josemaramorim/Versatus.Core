using Microsoft.EntityFrameworkCore;
using Versatus.AcessoGlobal.Domain.DTOs;
using Versatus.AcessoGlobal.Domain.Entities;
using Versatus.Framework.Validation;

namespace Versatus.AcessoGlobal.Domain.Services;

/// <summary>
/// Papéis Intermediador comercial e Agência — docs/spec_entidade_intermediador_agencia.md v1.0. Legado:
/// IntermediadorComercial.cs, IntermediadorComercialFilial.cs, Agencia.cs e as abas do FEntidade.cs.
/// </summary>
public partial class EntidadePapeisSimplesService
{
    /// <summary>VAL-IC-02 (IntermediadorComercialFilial.Validate).</summary>
    public const string MsgIdentificacaoObrigatoria = "Deve ser informado a identificação da empresa no intermediador comercial.";
    public const string MsgIdentificacaoMinimo = "A identificação da empresa no intermediador comercial, deve ter no MÍNIMO 2 (dois) caracteres.";
    /// <summary>IA-D3: mensagens novas (no legado, erro de banco: as colunas não aceitam nulo).</summary>
    public const string MsgBanco = "Deve ser informado o banco.";
    public const string MsgNumeroAgencia = "Deve ser informado o número da agência.";
    public const string MsgNomeAgencia = "Deve ser informado o nome da agência.";
    /// <summary>OP-AG-02 (binderControlAgencia_BeforeAction): aviso sem impedir.</summary>
    public const string AvisoDigitoAgencia = "Para geração do boleto e arquivo de remessa é necessário informar o dígito da agência bancária,\r\ncaso for utilizar estes processos.";
    /// <summary>IA-D5: mensagem nova (no legado, erro de FK do banco).</summary>
    public const string MsgAgenciaVinculadaConta = "A agência está vinculada a contas bancárias e não pode ser excluída.";

    public const int TamanhoIdentificacao = 60;
    public const int TamanhoNumeroAgencia = 4;
    public const int TamanhoDigitoAgencia = 1;
    public const int TamanhoNomeAgencia = 100;

    // ── Intermediador comercial ──

    /// <summary>OP-IC-01..03, VAL-IC-01/02 (IA-D2).</summary>
    public virtual async Task<List<ValidationError>> SincronizarIntermediadorAsync(int idEntidade, bool marcado, SalvarIntermediadorDto? dto,
        CancellationToken ct = default)
    {
        if (!marcado)
        {
            // OP-IC-03: as linhas de todas as filiais e depois o intermediador (a trava de venda é o RV da IA-D6).
            var linhas = await _context.IntermediadoresFilial.Where(f => f.IdIntermediadorComercial == idEntidade).ToListAsync(ct);
            var papel = await _context.Intermediadores.FirstOrDefaultAsync(p => p.Id == idEntidade, ct);
            if (linhas.Count > 0 || papel != null)
            {
                _context.IntermediadoresFilial.RemoveRange(linhas);
                await _context.SaveChangesAsync(ct);
                if (papel != null) _context.Intermediadores.Remove(papel);
                await _context.SaveChangesAsync(ct);
            }
            return new List<ValidationError>();
        }

        var categoria = dto == null ? null : new SalvarPapelCategoriaDto { IdCategoria = dto.IdCategoria, Ativo = dto.Ativo };
        var existia = await _context.Intermediadores.AsNoTracking().AnyAsync(p => p.Id == idEntidade, ct);
        // Valida a filial antes de gravar o papel (mesma transação, mas sem deixar a linha pela metade).
        var erros = dto != null && dto.AtivoFilial ? ValidarIdentificacao(dto.IdentificacaoIntermediador) : new List<ValidationError>();
        if (erros.Count > 0)
            return erros;

        erros = await SincronizarCategoriaAsync(_context.Intermediadores, "Intermediador", idEntidade, true, categoria, ct);
        if (erros.Count > 0)
            return erros;

        // OP-IC-02: a linha da filial logada. Bloco ausente num intermediador gravado: não mexe (IA-D2).
        if (existia && dto == null)
            return erros;
        var idFilial = _contexto.IdFilial;
        var linha = await _context.IntermediadoresFilial.FirstOrDefaultAsync(f => f.IdIntermediadorComercial == idEntidade && f.IdFilial == idFilial, ct);
        if (linha == null)
        {
            linha = new IntermediadorComercialFilial { IdIntermediadorComercial = idEntidade, IdFilial = idFilial };
            _context.IntermediadoresFilial.Add(linha);
        }
        linha.Ativo = dto?.AtivoFilial ?? false;
        // Setter Ativo do legado: desmarcar limpa a identificação.
        linha.IdentificacaoIntermediador = linha.Ativo ? Cortar(dto!.IdentificacaoIntermediador, TamanhoIdentificacao) : null;
        await _context.SaveChangesAsync(ct);
        return erros;
    }

    /// <summary>VAL-IC-02: com "Ativo na filial", a identificação é obrigatória e tem 2 caracteres ou mais.</summary>
    public static List<ValidationError> ValidarIdentificacao(string? identificacao)
    {
        var erros = new List<ValidationError>();
        var v = identificacao?.Trim();
        if (string.IsNullOrEmpty(v))
            erros.Add(new ValidationError("Intermediador.IdentificacaoIntermediador", MsgIdentificacaoObrigatoria));
        else if (v.Length < 2)
            erros.Add(new ValidationError("Intermediador.IdentificacaoIntermediador", MsgIdentificacaoMinimo));
        return erros;
    }

    public async Task<IntermediadorDadosDto> ObterIntermediadorAsync(int idEntidade, CancellationToken ct = default)
    {
        var p = await _context.Intermediadores.AsNoTracking().FirstOrDefaultAsync(x => x.Id == idEntidade, ct);
        if (p == null)
            return new IntermediadorDadosDto();
        var idFilial = _contexto.IdFilial;
        var f = await _context.IntermediadoresFilial.AsNoTracking()
            .FirstOrDefaultAsync(x => x.IdIntermediadorComercial == idEntidade && x.IdFilial == idFilial, ct);
        return await PreencherAsync(new IntermediadorDadosDto
        {
            IdCategoria = p.IdCategoria,
            AtivoFilial = f?.Ativo ?? false,
            IdentificacaoIntermediador = f?.IdentificacaoIntermediador,
        }, p, ct);
    }

    // ── Agência ──

    /// <summary>OP-AG-01/03, VAL-AG-01 (IA-D2, IA-D3, IA-D5).</summary>
    public virtual async Task<List<ValidationError>> SincronizarAgenciaAsync(int idEntidade, bool marcado, SalvarAgenciaDto? dto,
        CancellationToken ct = default)
    {
        var erros = new List<ValidationError>();
        var agencia = await _context.Agencias.FirstOrDefaultAsync(a => a.Id == idEntidade, ct);
        if (!marcado)
        {
            if (agencia != null)
            {
                if (await MotivoNaoExcluirAgenciaAsync(idEntidade, ct) is { } motivo)
                {
                    erros.Add(new ValidationError("Agencia", motivo));
                    return erros;
                }
                _context.Agencias.Remove(agencia);
                await _context.SaveChangesAsync(ct);
            }
            return erros;
        }
        if (agencia != null && dto == null)
            return erros; // IA-D2: bloco ausente não mexe no gravado

        var idBanco = dto?.IdBanco is > 0 ? dto.IdBanco : null;
        var numero = Cortar(dto?.Numero, TamanhoNumeroAgencia);
        var descricao = Cortar(dto?.Descricao, TamanhoNomeAgencia);
        if (idBanco == null)
            erros.Add(new ValidationError("Agencia.IdBanco", MsgBanco));
        else if (!await _context.Bancos.AsNoTracking().AnyAsync(b => b.IdBanco == idBanco, ct))
            erros.Add(new ValidationError("Agencia.IdBanco", CadastroRegras.MsgNaoCadastrado("Banco")));
        if (numero == null)
            erros.Add(new ValidationError("Agencia.Numero", MsgNumeroAgencia));
        if (descricao == null)
            erros.Add(new ValidationError("Agencia.Descricao", MsgNomeAgencia));
        if (erros.Count > 0)
            return erros;

        agencia = Auditar(_context.Agencias, agencia, idEntidade);
        agencia.IdBanco = idBanco!.Value;
        agencia.Numero = numero!;
        agencia.Digito = Cortar(dto!.Digito, TamanhoDigitoAgencia);
        agencia.Descricao = descricao!;
        agencia.Ativo = dto.Ativo;
        await _context.SaveChangesAsync(ct);
        return erros;
    }

    public async Task<AgenciaDadosDto> ObterAgenciaAsync(int idEntidade, CancellationToken ct = default)
    {
        var a = await _context.Agencias.AsNoTracking().FirstOrDefaultAsync(x => x.Id == idEntidade, ct);
        if (a == null)
            return new AgenciaDadosDto();
        var banco = await _context.Bancos.AsNoTracking().Where(b => b.IdBanco == a.IdBanco).Select(b => b.Descricao).FirstOrDefaultAsync(ct);
        return await PreencherAsync(new AgenciaDadosDto
        {
            IdBanco = a.IdBanco, DescricaoBanco = banco, Numero = a.Numero, Digito = a.Digito, Descricao = a.Descricao,
        }, a, ct);
    }

    /// <summary>OP-AG-02: agência ativa, de entidade ativa, sem dígito → o aviso; senão null.</summary>
    public virtual async Task<string?> AvisoAgenciaAsync(int idEntidade, CancellationToken ct = default)
    {
        var a = await _context.Agencias.AsNoTracking().Where(x => x.Id == idEntidade).Select(x => new { x.Ativo, x.Digito }).FirstOrDefaultAsync(ct);
        if (a == null || !a.Ativo || !string.IsNullOrEmpty(a.Digito)) return null;
        var entidadeAtiva = await _context.Entidades.AsNoTracking().Where(e => e.IdEntidade == idEntidade).Select(e => e.Ativo).FirstAsync(ct);
        return entidadeAtiva ? AvisoDigitoAgencia : null;
    }

    /// <summary>IA-D5: o motivo de não excluir a agência (usada em conta bancária), ou null.</summary>
    public async Task<string?> MotivoNaoExcluirAgenciaAsync(int idEntidade, CancellationToken ct = default) =>
        await _context.ContasBancariasAgencia.AsNoTracking().AnyAsync(c => c.IdAgencia == idEntidade, ct) ? MsgAgenciaVinculadaConta : null;
}
