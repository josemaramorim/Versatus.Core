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

/// <summary>Aba Intermediador comercial (spec_entidade_intermediador_agencia IA-D2). A filial é a logada (OP-IC-02).</summary>
public record SalvarIntermediadorDto
{
    public int? IdCategoria { get; init; }
    public bool Ativo { get; init; } = true;
    public bool AtivoFilial { get; init; }
    public string? IdentificacaoIntermediador { get; init; }
}

/// <summary>Aba Agência (IA-D2).</summary>
public record SalvarAgenciaDto
{
    public int? IdBanco { get; init; }
    public string? Numero { get; init; }
    public string? Digito { get; init; }
    public string? Descricao { get; init; }
    public bool Ativo { get; init; } = true;
}

/// <summary>Dados da aba Intermediador, com a linha da filial logada.</summary>
public record IntermediadorDadosDto : PapelCategoriaDadosDto
{
    public bool AtivoFilial { get; init; }
    public string? IdentificacaoIntermediador { get; init; }
}

/// <summary>Dados da aba Agência (DescricaoBanco = nome do banco, para a busca mostrar sem nova consulta).</summary>
public record AgenciaDadosDto : PapelAuditadoDadosDto
{
    public int? IdBanco { get; init; }
    public string? DescricaoBanco { get; init; }
    public string? Numero { get; init; }
    public string? Digito { get; init; }
    public string? Descricao { get; init; }
}
