namespace Versatus.AcessoGlobal.Domain.DTOs;

/// <summary>Abas Prospecto e Outro (spec_entidade_prospecto_outro_contador PC-D2): o que a tela grava com a Entidade.</summary>
public record SalvarPapelCategoriaDto
{
    public int? IdCategoria { get; init; }
    public bool Ativo { get; init; } = true;
}

/// <summary>Aba Contador (PC-D2). Nome e CPF só contam na jurídica (OP-CT-01/02).</summary>
public record SalvarContadorDto
{
    public string? Crc { get; init; }
    public bool Ativo { get; init; } = true;
    public string? NomeContador { get; init; }
    public string? CpfContador { get; init; }
}

/// <summary>Auditoria comum das abas (UI-PO-01, UI-CT-01). Existe = já gravado (o quadro de usuário só aparece assim).</summary>
public record PapelAuditadoDadosDto
{
    public bool Existe { get; init; }
    public bool Ativo { get; init; } = true;
    public string? UsuarioInclusao { get; init; }
    public DateTime? DataInclusao { get; init; }
    public DateTime? HoraInclusao { get; init; }
    public string? UsuarioAlteracao { get; init; }
    public DateTime? DataAlteracao { get; init; }
    public DateTime? HoraAlteracao { get; init; }
}

/// <summary>Dados das abas Prospecto e Outro.</summary>
public record PapelCategoriaDadosDto : PapelAuditadoDadosDto
{
    public int? IdCategoria { get; init; }
}

/// <summary>Dados da aba Contador.</summary>
public record ContadorDadosDto : PapelAuditadoDadosDto
{
    public string? Crc { get; init; }
    public string? NomeContador { get; init; }
    public string? CpfContador { get; init; }
}
