using System;
using Microsoft.EntityFrameworkCore;
using Versatus.Framework.Validation;

namespace Versatus.AcessoGlobal.Domain.Services;

/// <summary>Regras comuns dos cadastros dinâmicos — spec docs/spec_cadastro_dinamico.md §4 (comum aos três).</summary>
public static class CadastroRegras
{
    /// <summary>ControleErro.cs:283-284 (PropriedadeObrigatoria), com o rótulo do campo — como no Histórico padrão.</summary>
    public static string MsgObrigatorio(string rotulo) => $"O campo {rotulo} é obrigatório";

    /// <summary>VAL-CD-01 — nova: no legado o campo da tela limitava o tamanho.</summary>
    public static string MsgTamanho(string rotulo, int tamanho) => $"O campo {rotulo} deve ter no máximo {tamanho} caracteres.";

    /// <summary>OP-CD-01 (CD-D2) — nova: no legado a FK do banco recusava com erro de banco.</summary>
    public const string MsgEmUso = "Este registro está sendo usado e não pode ser excluído.";

    public static ValidationError? Obrigatorio(string campo, string rotulo, string? valor) =>
        string.IsNullOrWhiteSpace(valor) ? new ValidationError(campo, MsgObrigatorio(rotulo)) : null;

    public static ValidationError? Tamanho(string campo, string rotulo, string? valor, int tamanho) =>
        valor != null && valor.Length > tamanho ? new ValidationError(campo, MsgTamanho(rotulo, tamanho)) : null;

    /// <summary>
    /// OP-CI-04 / OP-BA-03 (CB-D1) — nova: no legado a tela só travava os campos e desligava o Excluir
    /// (PermiteAlterarCidade / PermiteAlterarBairro).
    /// </summary>
    public const string MsgRegistroSistema = "Este registro é do sistema e só pode ser alterado pelo usuário master.";

    /// <summary>Funcoes.UsuarioMaster (geral/Funcoes.cs:31).</summary>
    public const int UsuarioMaster = 1;

    /// <summary>PermiteAlterarCidade / PermiteAlterarBairro: registro novo, não do sistema ou usuário master.</summary>
    public static bool PermiteAlterar(bool sistema, int idUsuario) => !sistema || idUsuario == UsuarioMaster;

    /// <summary>
    /// Guarda técnica — nova: no legado a FK só podia ser escolhida no LookupEdit; na API o código pode não existir, e o
    /// banco recusaria com erro.
    /// </summary>
    public static string MsgNaoCadastrado(string rotulo) => $"O campo {rotulo} informado não está cadastrado.";

    /// <summary>Texto vazio vira null (coluna anulável), como o binder do legado.</summary>
    public static string? Opcional(string? valor) => string.IsNullOrEmpty(valor) ? null : valor;
}

/// <summary>Reconhece a recusa do banco por chave estrangeira (CD-D2). SQL Server: erro 547.</summary>
public interface IViolacaoChaveEstrangeira
{
    bool Eh(DbUpdateException erro);
}
