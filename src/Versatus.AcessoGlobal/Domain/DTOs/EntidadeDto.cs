using System;
using System.Collections.Generic;

namespace Versatus.AcessoGlobal.Domain.DTOs;

public record SalvarEntidadeDto
{
    public string Nome { get; init; } = string.Empty;
    public string? Apelido { get; init; }
    public string? Email { get; init; }
    public string? EmailNFE { get; init; }
    public string? EmailFinanceiro { get; init; }
    public string? EmailVenda { get; init; }
    public string? EmailCompra { get; init; }
    public string? HomePage { get; init; }
    public string? Observacao { get; init; }
    public string? InscricaoEstadual { get; init; }
    public string? InscricaoMunicipal { get; init; }
    public string? InscricaoSuframa { get; init; }
    public bool Ativo { get; init; } = true;
    public int TipoPessoa { get; init; } = 2; // 2 = Fisica, 3 = Juridica (DEC-007 — igual ao legado)
    public string? Cpf { get; init; }
    public string? Cnpj { get; init; }
    public string? Rg { get; init; }

    // Roles (Papéis)
    public bool IsCliente { get; init; }
    public bool IsFornecedor { get; init; }
    public bool IsTransportadora { get; init; }
    public bool IsComissionado { get; init; }
    public bool IsAgencia { get; init; }
    public bool IsFinanceira { get; init; }
    public bool IsFilial { get; init; }
    public bool IsFuncionario { get; init; }
    public bool IsObra { get; init; }
    public bool IsRepresentante { get; init; }
    public bool IsOutro { get; init; }
    public bool IsProspecto { get; init; }
    public bool IsContador { get; init; }
    public bool IsAluno { get; init; }
    public bool IsProfessor { get; init; }
    public bool IsIntermediador { get; init; }
}
