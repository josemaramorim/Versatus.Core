using Versatus.AcessoGlobal.Domain.DTOs;
using Versatus.AcessoGlobal.Domain.Entities;
using Versatus.Framework.Validation;

namespace Versatus.AcessoGlobal.Domain.Services;

/// <summary>
/// Dados gerais da física e da jurídica — docs/spec_entidade_dados_gerais.md v1.1 (RV-39a). Regras do legado em
/// Entidade.cs, EntidadeFisica.cs e EntidadeJuridica.cs; os códigos dos enumerados são os do legado (Regra 19).
/// </summary>
public static class EntidadeDadosGerais
{
    public const string ParSexoPadrao = "SexoPadrao"; // PAR-42
    public const string ParTipoValidacaoInscricaoEstadual = "TipoValidacaoInscricaoEstadual"; // PAR-51

    public const string MsgIeAvisar =
        "Para a entidade do tipo 'Contribuinte do ICMS', é aconselhável preenchimento da inscrição estadual para controles fiscais(nota e sped).";
    public const string MsgIeRecusar =
        "Para a entidade do tipo 'Contribuinte do ICMS', deve ser informado a inscrição estadual para controles fiscais(nota e sped).";

    /// <summary>Valor de parâmetro TipoValidacaoCampo lido como o legado (pelo nome; outro valor ou sem valor = 0).</summary>
    public enum TipoValidacaoLida { Zero, NaoValidar, Avisar, BloquearSalvar }

    /// <summary>ParametroValor.GetEnumerator: o nome do valor, sem diferenciar maiúsculas; outro valor vale 0.</summary>
    public static TipoValidacaoLida LerTipoValidacao(string? valor) => valor?.Trim().ToUpperInvariant() switch
    {
        "NAOVALIDAR" => TipoValidacaoLida.NaoValidar,
        "AVISAR" => TipoValidacaoLida.Avisar,
        "BLOQUEARSALVAR" => TipoValidacaoLida.BloquearSalvar,
        _ => TipoValidacaoLida.Zero,
    };

    /// <summary>OP-DG-05 / PAR-42: SexoPadrao lido pelo nome (Masculino, Feminino); outro valor ou sem valor = não informado.</summary>
    public static SexoTipo? LerSexoPadrao(string? valor) =>
        Enum.TryParse<SexoTipo>(valor?.Trim(), ignoreCase: true, out var s) && !int.TryParse(valor!.Trim(), out _) ? s : null;

    /// <summary>OP-DG-01 (SetIndicadorContribuinteICMSDefault).</summary>
    public static IndicadorContribuinteICMS ContribuintePadrao(EntidadeTipoPessoa tipo, bool fisicaTipoJuridica) =>
        tipo == EntidadeTipoPessoa.Fisica && !fisicaTipoJuridica
            ? IndicadorContribuinteICMS.NaoContribuinte
            : IndicadorContribuinteICMS.Contribuinte;

    /// <summary>Tem os dados da jurídica: jurídica ou física com característica de jurídica.</summary>
    public static bool TemJuridica(EntidadeTipoPessoa tipo, bool fisicaTipoJuridica) =>
        tipo == EntidadeTipoPessoa.Juridica || fisicaTipoJuridica;

    /// <summary>
    /// Aplica os Dados gerais do DTO na entidade (inclusão e alteração) e confere os códigos dos enumerados (VAL-DG-04)
    /// e as datas (VAL-DG-01..03). <paramref name="sexoPadrao"/>: PAR-42, só na inclusão (OP-DG-05).
    /// </summary>
    public static List<ValidationError> Aplicar(Entidade e, SalvarEntidadeDto dto, int id, bool inclusao, SexoTipo? sexoPadrao,
        DateTime hoje)
    {
        var erros = new List<ValidationError>();
        var tipo = e.TipoPessoa;
        var fisicaTipoJuridica = tipo == EntidadeTipoPessoa.Fisica && dto.FisicaTipoJuridica;

        e.IdNaturezaJuridica = dto.IdNaturezaJuridica is > 0 ? dto.IdNaturezaJuridica : null;
        e.AnexarBoletoEmailNfe = dto.AnexarBoletoEmailNfe;

        // Contribuinte ICMS (NOT NULL): sem valor ou 0 → padrão do tipo de pessoa (OP-DG-01, DG-D3).
        if (dto.ContribuinteICMS is null or 0)
            e.ContribuinteICMS = ContribuintePadrao(tipo, fisicaTipoJuridica);
        else if (Codigo<IndicadorContribuinteICMS>(dto.ContribuinteICMS, "contribuinte ICMS", erros) is { } c)
            e.ContribuinteICMS = c;

        if (tipo == EntidadeTipoPessoa.Fisica)
        {
            var f = e.PessoaFisica ??= new DadosPessoaFisica { IdEntidade = id };
            f.Cpf = dto.Cpf ?? string.Empty;
            f.Rg = dto.Rg ?? string.Empty;
            f.OrgaoEmissorRg = Vazio(dto.OrgaoEmissorRg);
            f.DataNascimento = dto.DataNascimento?.Date;
            f.DataEmissaoRg = dto.DataEmissaoRg?.Date;
            f.Sexo = Codigo<SexoTipo>(dto.Sexo, "sexo", erros) ?? (inclusao ? sexoPadrao : null);
            f.EstadoCivil = Codigo<EstadoCivilTipo>(dto.EstadoCivil, "estado civil", erros);
            f.IdGrauInstrucao = dto.IdGrauInstrucao is > 0 ? dto.IdGrauInstrucao : null;
            f.IdCidadeNascimento = dto.IdCidadeNascimento is > 0 ? dto.IdCidadeNascimento : null;
            f.FisicaTipoJuridica = dto.FisicaTipoJuridica;
            ValidarDatas(f, hoje, erros);
        }
        else
        {
            e.PessoaFisica = null;
        }

        if (TemJuridica(tipo, fisicaTipoJuridica))
        {
            var j = e.PessoaJuridica ??= new DadosPessoaJuridica { IdEntidade = id };
            if (tipo == EntidadeTipoPessoa.Juridica) j.Cnpj = dto.Cnpj ?? string.Empty;
            // OP-DG-03: razão social vazia → o Nome (razaoSocialPersistir).
            j.RazaoSocial = string.IsNullOrWhiteSpace(dto.RazaoSocial) ? e.Nome : dto.RazaoSocial.Trim();
            j.RegimeTributario = Codigo<RegimeTributarioTipo>(dto.RegimeTributario, "regime tributário", erros);
            j.Enquadramento = Codigo<EnquadramentoTipo>(dto.Enquadramento, "enquadramento", erros);
        }
        else
        {
            e.PessoaJuridica = null;
        }

        return erros;
    }

    /// <summary>VAL-DG-01..03 (EntidadeFisica.DataNascimento / DataEmissaoRg, GlobalUtil.ValidarDataInformadaDataAtual).</summary>
    public static void ValidarDatas(DadosPessoaFisica f, DateTime hoje, List<ValidationError> erros)
    {
        if (f.DataNascimento is { } n && n.Date >= hoje.Date)
            erros.Add(new ValidationError("DataNascimento",
                $"A data nascimento '{Br(n)}' informada deve ser INFERIOR a data atual ({Br(hoje)})."));

        if (f.DataEmissaoRg is { } r)
        {
            if (f.DataNascimento is { } nasc && r.Date < nasc.Date)
                erros.Add(new ValidationError("DataEmissaoRg",
                    $"A data emissão RG '{Br(r)}' informada deve ser SUPERIOR a data de nascimento ({Br(nasc)})."));
            else if (r.Date >= hoje.Date)
                erros.Add(new ValidationError("DataEmissaoRg",
                    $"A data emissão RG '{Br(r)}' informada deve ser INFERIOR a data atual ({Br(hoje)})."));
        }
    }

    /// <summary>
    /// Entidade.ValidarInscricaoEstadual: física sem característica de jurídica não confere; Isento → "ISENTO"; só
    /// dígitos, de 2 a 14; contribuinte com inscrição vazia segue o PAR-51 (VAL-DG-06).
    /// </summary>
    public static void ValidarInscricaoEstadual(Entidade e, string? par51, List<ValidationError> erros)
    {
        e.MensagemValidacaoIE = null;
        var fisicaTipoJuridica = e.PessoaFisica?.FisicaTipoJuridica == true;
        if (e.TipoPessoa == EntidadeTipoPessoa.Fisica && !fisicaTipoJuridica)
            return;

        if (e.ContribuinteICMS == IndicadorContribuinteICMS.Isento)
        {
            e.InscricaoEstadual = "ISENTO";
            return;
        }

        var s = e.InscricaoEstadual?.Trim();
        e.InscricaoEstadual = s;
        if (!string.IsNullOrEmpty(s))
        {
            var numeros = new string(s.Where(char.IsDigit).ToArray());
            if (numeros.Length == 0)
                erros.Add(new ValidationError("InscricaoEstadual", "Deve ser informado para inscrição estadual somente caracteres numéricos."));
            else if (numeros.Length < 2 || numeros.Length > 14)
                erros.Add(new ValidationError("InscricaoEstadual",
                    "Deve ser informado no mínimo 2 e no máximo 14 caracteres numéricos para inscrição estadual."));
            return;
        }

        if (e.ContribuinteICMS != IndicadorContribuinteICMS.Contribuinte)
            return;

        switch (LerTipoValidacao(par51))
        {
            case TipoValidacaoLida.NaoValidar:
                return;
            case TipoValidacaoLida.Avisar:
                e.MensagemValidacaoIE = MsgIeAvisar;
                return;
            default: // BloquearSalvar e 0 (sem valor ou número gravado): o legado recusa.
                erros.Add(new ValidationError("InscricaoEstadual", MsgIeRecusar));
                return;
        }
    }

    /// <summary>
    /// VAL-DG-07 — Entidade.Validate/ValidarEmail, na ordem do legado: Email, EmailCompra, EmailFinanceiro, EmailVenda e
    /// EmailNFE, com a expressão de Funcoes.ValidaEnderecoEmail (texto 8 de Entidade).
    /// </summary>
    public static void ValidarEmails(Entidade e, List<ValidationError> erros)
    {
        foreach (var (campo, valor) in new[] { ("Email", e.Email), ("EmailCompra", e.EmailCompra), ("EmailFinanceiro", e.EmailFinanceiro),
                     ("EmailVenda", e.EmailVenda), ("EmailNFE", e.EmailNFE) })
        {
            if (!string.IsNullOrEmpty(valor) && !EntidadeTelefoneContatoService.EmailValido(valor))
                erros.Add(new ValidationError(campo, $"O endereço de e-mail informado '{valor}' não está preenchido corretamente."));
        }
    }

    /// <summary>VAL-DG-04: código do enumerado do legado; null/0 = não informado.</summary>
    private static T? Codigo<T>(int? codigo, string campo, List<ValidationError> erros) where T : struct, Enum
    {
        if (codigo is null or 0) return null;
        if (Enum.IsDefined(typeof(T), codigo.Value)) return (T)Enum.ToObject(typeof(T), codigo.Value);
        erros.Add(new ValidationError(campo, $"Código de {campo} inválido: {codigo}."));
        return null;
    }

    private static string? Vazio(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();
    private static string Br(DateTime d) => d.ToString("dd/MM/yyyy");
}
