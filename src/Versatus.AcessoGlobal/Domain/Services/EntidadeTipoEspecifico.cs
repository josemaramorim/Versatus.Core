using Versatus.AcessoGlobal.Domain.Entities;
using Versatus.AcessoGlobal.Domain.Location;
using Versatus.Framework.Validation;

namespace Versatus.AcessoGlobal.Domain.Services;

/// <summary>
/// Tipo específico da Entidade — docs/spec_entidade_dados_gerais.md (RV-39b: OP-TE-01/02, VAL-TE-01..03). Regras do
/// legado em Entidade.cs (SetDefaultTipoEspecificoEntidade, ValidarTipoEspecificoEntidadeDefault,
/// SetEntidadeFisicaJuridicaTipoEspecifico) e FEntidade.cs (ValidarConfiguracaoTipoEspecificoEntidade).
/// </summary>
public static class EntidadeTipoEspecifico
{
    public const string ParPadraoFisica = "TipoEspecificoEntidadeFisica"; // PAR-48
    public const string ParPadraoJuridica = "TipoEspecificoEntidadeJuridica"; // PAR-49
    public const string ParValidacao = "TipoValidacaoTipoEspecificoEntidade"; // PAR-52
    public const string ParValidacaoCliente = "TipoValidacaoTipoEspecificoEntidadeCliente"; // PAR-53
    public const string ParValidacaoFornecedor = "TipoValidacaoTipoEspecificoEntidadeFornecedor"; // PAR-54

    public const string MsgAvisar = "É recomendado preencher o tipo específico da entidade.";
    public const string MsgBloquear = "Deve ser informado o tipo específico da entidade.";

    /// <summary>Descrição do tipo de pessoa (GLOTIPOENUMERADO 2 e 3), usada nas mensagens do legado.</summary>
    public static string Label(EntidadeTipoPessoa tipo) => tipo == EntidadeTipoPessoa.Fisica ? "Fisica" : "Juridica";

    public static string MsgPadraoOutroTipo(EntidadeTipoPessoa tipo) =>
        $"Para o parâmetro 'Tipo específico entidade padrão p/ pessoa '{Label(tipo)}', deve ser informado o tipo específico da entidade do tipo '{Label(tipo)}'.";

    public static string MsgOutroTipo(EntidadeTipoPessoa tipo) =>
        $"Deve ser informado tipo específico da entidade do tipo '{Label(tipo)}'.";

    /// <summary>OP-TE-01: o parâmetro do tipo de pessoa (PAR-48 física, PAR-49 jurídica).</summary>
    public static string ParametroPadrao(EntidadeTipoPessoa tipo) =>
        tipo == EntidadeTipoPessoa.Fisica ? ParPadraoFisica : ParPadraoJuridica;

    /// <summary>ParametroValor(...).ValorInt: número maior que zero; senão sem padrão.</summary>
    public static int? LerPadrao(string? valor) => int.TryParse(valor?.Trim(), out var id) && id > 0 ? id : null;

    /// <summary>
    /// OP-TE-01 + VAL-TE-01: o padrão do parâmetro na inclusão. Tipo do parâmetro de outro tipo de pessoa recusa a
    /// inclusão, como o legado (a exceção vinha ao criar a entidade); tipo que não existe é ignorado.
    /// </summary>
    public static int? Padrao(int? idParametro, TipoEspecificoEntidade? tipoDoParametro, EntidadeTipoPessoa tipoPessoa,
        List<ValidationError> erros)
    {
        if (idParametro is null || tipoDoParametro is null) return null;
        if (tipoDoParametro.FisicaJuridica == tipoPessoa) return idParametro;
        erros.Add(new ValidationError("IdTipoEspecificoEntidade", MsgPadraoOutroTipo(tipoPessoa)));
        return null;
    }

    /// <summary>VAL-TE-02: o tipo escolhido é do tipo de pessoa da entidade (a busca do legado só mostrava esses).</summary>
    public static void ValidarTipo(int? id, TipoEspecificoEntidade? tipo, EntidadeTipoPessoa tipoPessoa, List<ValidationError> erros)
    {
        if (id is null) return;
        if (tipo is null)
            erros.Add(new ValidationError("IdTipoEspecificoEntidade", $"Código de tipo específico inválido: {id}."));
        else if (tipo.FisicaJuridica != tipoPessoa)
            erros.Add(new ValidationError("IdTipoEspecificoEntidade", MsgOutroTipo(tipoPessoa)));
    }

    /// <summary>OP-TE-02: tipo de física com "Auto marcar física/jurídica" marca a característica de jurídica.</summary>
    public static bool MarcaCaracteristica(TipoEspecificoEntidade? tipo, EntidadeTipoPessoa tipoPessoa) =>
        tipo is { FisicaJuridica: EntidadeTipoPessoa.Fisica, AutoMarcarEntidadeFisicaJuridica: true } &&
        tipoPessoa == EntidadeTipoPessoa.Fisica;

    /// <summary>GetIndexValidacaoTipoEntidade: 0 não confere, 1 avisa, 2 recusa.</summary>
    public static int Indice(string? valor) => EntidadeDadosGerais.LerTipoValidacao(valor) switch
    {
        EntidadeDadosGerais.TipoValidacaoLida.Avisar => 1,
        EntidadeDadosGerais.TipoValidacaoLida.BloquearSalvar => 2,
        _ => 0,
    };

    /// <summary>
    /// VAL-TE-03 (ValidarConfiguracaoTipoEspecificoEntidade), só sem tipo específico: PAR-52; se não recusar e é cliente
    /// ativo, o PAR-53; se ainda não recusar e é fornecedor ativo, o PAR-54. Devolve o aviso (1) ou põe o erro (2).
    /// </summary>
    public static string? ValidarObrigatoriedade(int? id, string? par52, bool clienteAtivo, string? par53,
        bool fornecedorAtivo, string? par54, List<ValidationError> erros)
    {
        if (id is not null) return null;
        var indice = Indice(par52);
        if (indice < 2 && clienteAtivo) indice = Indice(par53);
        if (indice < 2 && fornecedorAtivo) indice = Indice(par54);
        if (indice == 2)
        {
            erros.Add(new ValidationError("IdTipoEspecificoEntidade", MsgBloquear));
            return null;
        }
        return indice == 1 ? MsgAvisar : null;
    }
}
