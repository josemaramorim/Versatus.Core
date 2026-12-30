using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Versatus.AcessoGlobal.Domain.DTOs;
using Versatus.AcessoGlobal.Domain.Entities;
using Versatus.AcessoGlobal.Domain.Repositories;
using Versatus.AcessoGlobal.Infrastructure;
using Versatus.Framework.Validation;

namespace Versatus.AcessoGlobal.Domain.Services;

/// <summary>
/// Regras dos telefones e contatos da Entidade — docs/spec_entidade_telefones_contatos.md v1.0. Legado:
/// EntidadeTelefone.cs, EntidadeTelefoneLista.ValidarFone, EntidadeContato.cs (setters), Entidade.Validate,
/// AcessoGlobalFactory.ValidacaoCpfCnpj, GlobalUtil.ValidarDataInformadaDataAtual e Funcoes.ValidaEnderecoEmail.
/// </summary>
public class EntidadeTelefoneContatoService
{
    // ── Mensagens do legado, copiadas como estão ──
    public const string MsgTelefoneTamanho = "O telefone deve conter no mínimo 6 e no máximo 14 caracteres.\r\nVerifique na(s) linha(s) abaixo:\r\n\r\n{0}"; // VAL-TE-01
    public const string MsgContatoRepetido = "Este tipo de contato com o nome já foram informados."; // VAL-CO-01
    public const string MsgCpfInvalido = "CNPJ ou CPF inválido."; // VAL-CO-02 (ValorInvalidoMensagem.CnpjCpfInvalido)
    public const string MsgNascimento = "A data nascimento '{0}' informada deve ser INFERIOR a data atual ({1})."; // VAL-CO-04
    public const string MsgEmail = "O endereço de e-mail informado '{0}' NÃO está preenchido corretamente."; // VAL-CO-05

    // ── Mensagens novas (RT-D3: obrigatórios que no legado davam erro de banco) ──
    public const string MsgTipoTelefone = "Deve ser informado o tipo do telefone."; // VAL-TE-02
    public const string MsgTipoContato = "Deve ser informado o tipo do contato."; // VAL-CO-06
    public const string MsgNomeContato = "Deve ser informado o nome do contato."; // VAL-CO-06

    /// <summary>PAR-03 (Regra 21): parâmetro de Sistema.</summary>
    public const string ParAceitaCnpjCpfInvalido = "AceitaCnpjCpfInvalido";

    /// <summary>Expressão de Funcoes.ValidaEnderecoEmail (legado), com o mesmo limite de 500 ms.</summary>
    private static readonly Regex ExpressaoEmail = new(
        @"^[A-Za-z0-9](([_\.\-]?[a-zA-Z0-9-_\.\-]+)*)@([A-Za-z0-9]+)(([\.\-]?[a-zA-Z0-9]+)*)\.([A-Za-z]{2,})$",
        RegexOptions.IgnoreCase, TimeSpan.FromMilliseconds(500));

    private static readonly CultureInfo PtBr = new("pt-BR");

    private readonly AcessoGlobalReadDbContext _read;
    private readonly IParametroRepository _parametros;

    public EntidadeTelefoneContatoService(AcessoGlobalReadDbContext read, IParametroRepository parametros)
    {
        _read = read;
        _parametros = parametros;
    }

    // ── Conversões (OP-TE-02 / OP-CO-02: texto só com espaços vira nulo — ObjetoNegocio.CheckFieldString) ──

    public static string? Texto(string? valor) => string.IsNullOrWhiteSpace(valor) ? null : valor;

    public static string? SoDigitos(string? valor)
    {
        if (valor == null) return null;
        var s = new string(valor.Where(char.IsDigit).ToArray());
        return s.Length == 0 ? null : s;
    }

    public static EntidadeTelefone ParaEntidade(int idEntidade, SalvarEntidadeTelefoneDto d) => new()
    {
        IdEntidadeTelefone = d.IdEntidadeTelefone ?? 0,
        IdEntidade = idEntidade,
        TipoTelefone = d.TipoTelefone is int t ? (TelefoneTipo)t : null,
        Ddd = Texto(d.Ddd),
        Ddi = Texto(d.Ddi),
        Telefone = Texto(d.Telefone),
        Observacao = Texto(d.Observacao),
    };

    public static EntidadeContato ParaEntidade(int idEntidade, SalvarEntidadeContatoDto d) => new()
    {
        IdEntidadeContato = d.IdEntidadeContato ?? 0,
        IdEntidade = idEntidade,
        IdTipoContato = d.IdTipoContato ?? 0,
        Nome = Texto(d.Nome) ?? string.Empty,
        Cpf = SoDigitos(d.Cpf), // máscara de CPF, grava só os dígitos
        Rg = Texto(d.Rg),
        DataNascimento = d.DataNascimento?.Date,
        Ddi = Texto(d.Ddi),
        Ddd = Texto(d.Ddd),
        Telefone = Texto(d.Telefone),
        Email = Texto(d.Email),
        Observacao = Texto(d.Observacao),
    };

    public static SalvarEntidadeTelefoneDto ParaDto(EntidadeTelefone t) => new()
    {
        IdEntidadeTelefone = t.IdEntidadeTelefone, TipoTelefone = (int?)t.TipoTelefone, Ddd = t.Ddd, Ddi = t.Ddi,
        Telefone = t.Telefone, Observacao = t.Observacao,
    };

    public static SalvarEntidadeContatoDto ParaDto(EntidadeContato c) => new()
    {
        IdEntidadeContato = c.IdEntidadeContato, IdTipoContato = c.IdTipoContato, Nome = c.Nome, Cpf = c.Cpf, Rg = c.Rg,
        DataNascimento = c.DataNascimento, Ddi = c.Ddi, Ddd = c.Ddd, Telefone = c.Telefone, Email = c.Email,
        Observacao = c.Observacao,
    };

    // ── Telefones (VAL-TE-01, VAL-TE-02) ──

    /// <summary>VAL-TE-01 — EntidadeTelefoneLista.ValidarFone: as linhas (1, 2, ...) com telefone preenchido fora de 6..14.</summary>
    public static string? ValidarTamanhoTelefones(IReadOnlyList<EntidadeTelefone> telefones)
    {
        string? linhas = null;
        for (var i = 0; i < telefones.Count; i++)
        {
            var t = telefones[i].Telefone;
            if (string.IsNullOrEmpty(t)) continue;
            if (t.Length < 6 || t.Length > 14) linhas += $"Lin:{i + 1}\r\n";
        }
        return linhas == null ? null : string.Format(MsgTelefoneTamanho, linhas);
    }

    public static List<ValidationError> ValidarTelefones(IReadOnlyList<EntidadeTelefone> telefones)
    {
        var erros = new List<ValidationError>();
        foreach (var t in telefones)
        {
            if (t.TipoTelefone is not TelefoneTipo tipo || !Enum.IsDefined(tipo)) // Regra 19: só 14..17
                erros.Add(new ValidationError("TipoTelefone", MsgTipoTelefone));
            AddSe(erros, CadastroRegras.Tamanho("Ddd", "DDD", t.Ddd, 3));
            AddSe(erros, CadastroRegras.Tamanho("Ddi", "DDI", t.Ddi, 3));
            AddSe(erros, CadastroRegras.Tamanho("Telefone", "Telefone", t.Telefone, 15));
            AddSe(erros, CadastroRegras.Tamanho("Observacao", "Observação", t.Observacao, 30));
        }
        var tamanho = ValidarTamanhoTelefones(telefones);
        if (tamanho != null) erros.Add(new ValidationError("Telefones", tamanho));
        return erros;
    }

    // ── Contatos (VAL-CO-01..06) ──

    /// <summary>VAL-CO-05 — Funcoes.ValidaEnderecoEmail: vários e-mails separados por ";", cada um pela expressão.</summary>
    public static bool EmailValido(string? email)
    {
        if (string.IsNullOrEmpty(email)) return false;
        try
        {
            return email.Split(';').All(e => ExpressaoEmail.IsMatch(e));
        }
        catch (RegexMatchTimeoutException)
        {
            return false; // o legado devolve falso no estouro do tempo
        }
    }

    /// <summary>VAL-CO-04 — GlobalUtil.ValidarDataInformadaDataAtual: a data tem de ser anterior a hoje.</summary>
    public static string? ValidarNascimento(DateTime? data, DateTime hoje) =>
        data is DateTime d && d.Date >= hoje.Date
            ? string.Format(MsgNascimento, d.ToString("dd/MM/yyyy", PtBr), hoje.ToString("dd/MM/yyyy", PtBr))
            : null;

    /// <summary>VAL-CO-02 — AcessoGlobalFactory.ValidacaoCpfCnpj: vazio ou válido passa; inválido só com o PAR-03 ligado.</summary>
    public static bool CpfAceito(string? cpf, bool aceitaInvalido) =>
        string.IsNullOrEmpty(cpf) || aceitaInvalido || EntidadeService.ValidarCPF(cpf);

    /// <summary>VAL-CO-01, 02, 04, 05 e 06 sem banco (o servidor repete as do diálogo).</summary>
    public static List<ValidationError> ValidarContatos(IReadOnlyList<EntidadeContato> contatos, bool aceitaCpfInvalido, DateTime hoje)
    {
        var erros = new List<ValidationError>();
        for (var i = 0; i < contatos.Count; i++)
        {
            var c = contatos[i];
            if (c.IdTipoContato <= 0) erros.Add(new ValidationError("IdTipoContato", MsgTipoContato));
            if (string.IsNullOrEmpty(c.Nome)) erros.Add(new ValidationError("Nome", MsgNomeContato));
            else if (c.IdTipoContato > 0 && contatos.Take(i).Any(o => o.IdTipoContato == c.IdTipoContato
                         && string.Equals(o.Nome, c.Nome, StringComparison.OrdinalIgnoreCase)))
                erros.Add(new ValidationError("Nome", MsgContatoRepetido));

            if (!CpfAceito(c.Cpf, aceitaCpfInvalido)) erros.Add(new ValidationError("Cpf", MsgCpfInvalido));
            var nascimento = ValidarNascimento(c.DataNascimento, hoje);
            if (nascimento != null) erros.Add(new ValidationError("DataNascimento", nascimento));
            if (!string.IsNullOrEmpty(c.Email) && !EmailValido(c.Email))
                erros.Add(new ValidationError("Email", string.Format(MsgEmail, c.Email)));

            AddSe(erros, CadastroRegras.Tamanho("Nome", "Nome", c.Nome, 50));
            AddSe(erros, CadastroRegras.Tamanho("Cpf", "CPF", c.Cpf, 11));
            AddSe(erros, CadastroRegras.Tamanho("Rg", "RG", c.Rg, 15));
            AddSe(erros, CadastroRegras.Tamanho("Ddi", "DDI", c.Ddi, 3));
            AddSe(erros, CadastroRegras.Tamanho("Ddd", "DDD", c.Ddd, 3));
            AddSe(erros, CadastroRegras.Tamanho("Telefone", "Telefone", c.Telefone, 15));
            AddSe(erros, CadastroRegras.Tamanho("Email", "E-mail", c.Email, 50));
        }
        return erros;
    }

    /// <summary>Contatos: as regras sem banco, o PAR-03 e o tipo de contato cadastrado.</summary>
    public async Task<List<ValidationError>> ValidarContatosAsync(IReadOnlyList<EntidadeContato> contatos, CancellationToken ct = default)
    {
        if (contatos.Count == 0) return [];
        var erros = ValidarContatos(contatos, await AceitaCpfInvalidoAsync(ct), DateTime.Today);
        var tipos = contatos.Where(c => c.IdTipoContato > 0).Select(c => c.IdTipoContato).Distinct().ToList();
        var existentes = await _read.TiposContato.AsNoTracking().Where(t => tipos.Contains(t.IdTipoContato))
            .Select(t => t.IdTipoContato).ToListAsync(ct);
        if (tipos.Except(existentes).Any())
            erros.Add(new ValidationError("IdTipoContato", CadastroRegras.MsgNaoCadastrado("Tipo de contato")));
        return erros;
    }

    /// <summary>PAR-03: o banco grava "True"/"False"; sem valor = desligado.</summary>
    public async Task<bool> AceitaCpfInvalidoAsync(CancellationToken ct = default)
    {
        var v = await _parametros.GetParametroValorAsync(ParAceitaCnpjCpfInvalido, ct);
        return string.Equals(v, "true", StringComparison.OrdinalIgnoreCase) || v == "1";
    }

    private static void AddSe(List<ValidationError> erros, ValidationError? e)
    {
        if (e != null) erros.Add(e);
    }
}
