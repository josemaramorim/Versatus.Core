using System;

namespace Versatus.AcessoGlobal.Domain.DTOs;

public record CriarFornecedorDto
{
    public int? IdEntidade { get; init; }
    public CriarEntidadeDto? NovaEntidade { get; init; }
    public string? CodigoAlternativo { get; init; }
    public string? ContaContabil { get; init; }
    public bool Ativo { get; init; } = true;
    public bool IsFornecedorCotacao { get; init; }
    public int? IdCategoria { get; init; }
    public int? IdCondicaoPagamento { get; init; }
}

public record FornecedorResponseDto(
    int IdFornecedor,
    string Nome,
    string? CodigoAlternativo,
    string? ContaContabil,
    bool Ativo
);

/// <summary>Aba Fornecedor (spec_entidade_fornecedor_parte1 FN-D2): o que a tela grava com a Entidade.</summary>
public record SalvarFornecedorDto
{
    public int? IdCategoria { get; init; }
    public int? IdCondicaoPagamento { get; init; }
    public string? CodigoAlternativo { get; init; }
    /// <summary>OP-FN-01: padrão 1, como o construtor do legado.</summary>
    public bool FornecedorCotacao { get; init; } = true;
    public bool Ativo { get; init; } = true;
    /// <summary>Sub-aba 1 Representante: os ids. Null = não veio (não mexe no gravado).</summary>
    public List<int>? Representantes { get; init; }
    /// <summary>Sub-aba 2 Contas. Null = não veio (não mexe no gravado).</summary>
    public List<SalvarFornecedorContaDto>? Contas { get; init; }
}

/// <summary>Uma conta bancária do fornecedor. IdFornecedorConta null ou de outro fornecedor = linha nova.</summary>
public record SalvarFornecedorContaDto
{
    public int? IdFornecedorConta { get; init; }
    public int IdBanco { get; init; }
    public string? Agencia { get; init; }
    public string? DigitoAgencia { get; init; }
    public string? ContaCorrente { get; init; }
    public string? DigitoConta { get; init; }
    public string? TipoConta { get; init; }
    public string? Favorecido { get; init; }
    public string? CpfCnpjFavorecido { get; init; }
    public string? Complemento { get; init; }
}

/// <summary>Um representante da sub-aba, com o nome para a grade.</summary>
public record FornecedorRepresentanteDadosDto(int IdRepresentante, string? Nome);

/// <summary>Uma conta da sub-aba, com o nome do banco para a grade.</summary>
public record FornecedorContaDadosDto : SalvarFornecedorContaDto
{
    public string? DescricaoBanco { get; init; }
}

/// <summary>Dados da aba Fornecedor (FN-D2). Existe = já gravado (a sub-aba Complemento só aparece assim, FN-D6).</summary>
public record FornecedorDadosDto
{
    public bool Existe { get; init; }
    public int? IdCategoria { get; init; }
    public int? IdCondicaoPagamento { get; init; }
    public string? CodigoAlternativo { get; init; }
    public bool FornecedorCotacao { get; init; } = true;
    public bool Ativo { get; init; } = true;
    public List<FornecedorRepresentanteDadosDto> Representantes { get; init; } = new();
    public List<FornecedorContaDadosDto> Contas { get; init; } = new();
    public string? UsuarioInclusao { get; init; }
    public DateTime? DataInclusao { get; init; }
    public DateTime? HoraInclusao { get; init; }
    public string? UsuarioAlteracao { get; init; }
    public DateTime? DataAlteracao { get; init; }
    public DateTime? HoraAlteracao { get; init; }
}
