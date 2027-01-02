using System;
using System.Collections.Generic;

namespace Versatus.AcessoGlobal.Domain.DTOs;

public record SalvarEntidadeDto
{
    public string Nome { get; init; } = string.Empty;
    /// <summary>Razão social da jurídica e da física com característica de jurídica (OP-DG-03).</summary>
    public string? RazaoSocial { get; init; }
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

    // Dados gerais (spec_entidade_dados_gerais): códigos dos enumerados do legado (Regra 19); null = não informado.
    public int? IdNaturezaJuridica { get; init; }
    public int? IdTipoEspecificoEntidade { get; init; } // RV-39b
    public int? ContribuinteICMS { get; init; }
    public bool AnexarBoletoEmailNfe { get; init; }
    public int? Sexo { get; init; }
    public int? EstadoCivil { get; init; }
    public DateTime? DataNascimento { get; init; }
    public string? OrgaoEmissorRg { get; init; }
    public DateTime? DataEmissaoRg { get; init; }
    public int? IdGrauInstrucao { get; init; }
    public int? IdCidadeNascimento { get; init; }
    public bool FisicaTipoJuridica { get; init; }
    public int? RegimeTributario { get; init; }
    public int? Enquadramento { get; init; }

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

    /// <summary>
    /// Endereços (spec_entidade_enderecos OP-EN-12): a lista inteira, gravada com a entidade. Null: os gravados ficam como
    /// estão (e são conferidos pelas regras da lista).
    /// </summary>
    public IReadOnlyList<SalvarEntidadeEnderecoDto>? Enderecos { get; init; }

    /// <summary>Telefones (spec_entidade_telefones_contatos OP-TE-03): a lista inteira. Null: os gravados ficam.</summary>
    public IReadOnlyList<SalvarEntidadeTelefoneDto>? Telefones { get; init; }

    /// <summary>Contatos (spec_entidade_telefones_contatos OP-CO-03): a lista inteira. Null: os gravados ficam.</summary>
    public IReadOnlyList<SalvarEntidadeContatoDto>? Contatos { get; init; }

    /// <summary>CNAEs da jurídica (spec_entidade_cnaes_empresas OP-CN-04): a lista inteira. Null: os gravados ficam.</summary>
    public IReadOnlyList<SalvarEntidadeCnaeDto>? Cnaes { get; init; }

    /// <summary>
    /// Empresas vinculadas (spec_entidade_cnaes_empresas §3): a lista inteira, só na alteração. Null, ou o parâmetro
    /// DisponibilizaEntidadeEmpresa ligado (UI-EE-02): os gravados ficam.
    /// </summary>
    public IReadOnlyList<SalvarEntidadeEmpresaDto>? Empresas { get; init; }

    /// <summary>
    /// Aba Cliente (spec_entidade_cliente_parte1 CL-D2), só com o papel Cliente marcado. Null: os campos gravados ficam
    /// como estão; num cliente novo valem os padrões (CL-01, CL-02).
    /// </summary>
    public SalvarClienteDto? Cliente { get; init; }

    /// <summary>Aba Representante (spec_entidade_representante RP-D2). Null: num representante novo valem os padrões; um gravado fica como está.</summary>
    public SalvarRepresentanteDto? Representante { get; init; }

    /// <summary>Abas Prospecto, Outro e Contador (spec_entidade_prospecto_outro_contador PC-D2). Null: num papel novo valem
    /// os padrões; um gravado fica como está.</summary>
    public SalvarPapelCategoriaDto? Prospecto { get; init; }
    public SalvarPapelCategoriaDto? Outro { get; init; }
    public SalvarContadorDto? Contador { get; init; }

    /// <summary>Abas Intermediador comercial e Agência (spec_entidade_intermediador_agencia IA-D2).</summary>
    public SalvarIntermediadorDto? Intermediador { get; init; }
    public SalvarAgenciaDto? Agencia { get; init; }

    /// <summary>Aba Fornecedor (spec_entidade_fornecedor_parte1 FN-D2). Null: num fornecedor novo valem os padrões; um gravado fica como está.</summary>
    public SalvarFornecedorDto? Fornecedor { get; init; }
}

/// <summary>Um CNAE da jurídica (GLOENTIDADEJURIDICACNAE). Sem id: CNAE novo.</summary>
public record SalvarEntidadeCnaeDto
{
    public int? IdEntidadeJuridicaCnae { get; init; }
    public int? IdCnae { get; init; }
    public bool CnaePrincipal { get; init; }
}

/// <summary>Uma empresa em que a entidade está disponível (GLOENTIDADEEMPRESA).</summary>
public record SalvarEntidadeEmpresaDto
{
    public int? IdEmpresa { get; init; }
    public bool Ativo { get; init; } = true;
}

/// <summary>Um telefone da entidade (GLOENTIDADETELEFONE). Sem id: telefone novo. TipoTelefone: 14, 15, 16 ou 17.</summary>
public record SalvarEntidadeTelefoneDto
{
    public int? IdEntidadeTelefone { get; init; }
    public int? TipoTelefone { get; init; }
    public string? Ddd { get; init; }
    public string? Ddi { get; init; }
    public string? Telefone { get; init; }
    public string? Observacao { get; init; }
}

/// <summary>Um contato da entidade (GLOENTIDADECONTATO). Sem id: contato novo.</summary>
public record SalvarEntidadeContatoDto
{
    public int? IdEntidadeContato { get; init; }
    public int? IdTipoContato { get; init; }
    public string? Nome { get; init; }
    public string? Cpf { get; init; }
    public string? Rg { get; init; }
    public DateTime? DataNascimento { get; init; }
    public string? Ddi { get; init; }
    public string? Ddd { get; init; }
    public string? Telefone { get; init; }
    public string? Email { get; init; }
    public string? Observacao { get; init; }
}

/// <summary>Um endereço da entidade (GLOENTIDADEENDERECO). Sem id: endereço novo. TipoEndereco: 10, 11, 12 ou 327.</summary>
public record SalvarEntidadeEnderecoDto
{
    public int? IdEntidadeEndereco { get; init; }
    public int TipoEndereco { get; init; } = 10;
    public bool Ativo { get; init; } = true;
    public bool Padrao { get; init; }
    public string? Cep { get; init; }
    public int? IdCidade { get; init; }
    public int? IdTipoLogradouro { get; init; }
    public string? Logradouro { get; init; }
    public int? Numero { get; init; }
    public string? Complemento { get; init; }
    public int? IdBairro { get; init; }
    public string? CaixaPostal { get; init; }
}

/// <summary>
/// Resultado de OP-EN-03/04/05 (troca do CEP ou da cidade): os campos do endereço como ficam, com as descrições para a
/// tela. Cidade 0 = sem cidade.
/// </summary>
public record EnderecoSugestaoDto(
    string? Cep, int IdCidade, int? IdTipoLogradouro, string? Logradouro, string? Complemento, int? IdBairro,
    string? DescricaoCidade, string? Uf, string? Pais, string? DescricaoBairro, string? DescricaoTipoLogradouro);
