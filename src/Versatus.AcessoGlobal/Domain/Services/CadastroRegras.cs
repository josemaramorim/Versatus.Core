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

    /// <summary>Texto vazio vira null (coluna anulável), como o binder do legado.</summary>
    public static string? Opcional(string? valor) => string.IsNullOrEmpty(valor) ? null : valor;
}

/// <summary>Reconhece a recusa do banco por chave estrangeira (CD-D2). SQL Server: erro 547.</summary>
public interface IViolacaoChaveEstrangeira
{
    bool Eh(DbUpdateException erro);
}
