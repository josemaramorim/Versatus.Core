namespace Versatus.AcessoGlobal.Domain.DTOs;

/// <summary>Aba Representante (spec_entidade_representante RP-D2): o que a tela grava com a Entidade.</summary>
public record SalvarRepresentanteDto
{
    public int? IdCategoria { get; init; }
    public bool Ativo { get; init; } = true;
}

/// <summary>Dados da aba Representante (RP-D4). Existe = já gravado (o quadro de usuário só aparece assim, UI-RP-01).</summary>
public record RepresentanteDadosDto
{
    public bool Existe { get; init; }
    public int? IdCategoria { get; init; }
    public bool Ativo { get; init; } = true;
    public string? UsuarioInclusao { get; init; }
    public DateTime? DataInclusao { get; init; }
    public DateTime? HoraInclusao { get; init; }
    public string? UsuarioAlteracao { get; init; }
    public DateTime? DataAlteracao { get; init; }
    public DateTime? HoraAlteracao { get; init; }
}
