using System;

namespace Versatus.AcessoGlobal.Domain.DTOs;

/// <summary>
/// Campos da aba Cliente da Entidade (parte 1) — docs/spec_entidade_cliente_parte1.md §1.1. Vão para GLOCLIENTE, para a
/// linha da filial logada (GLOCLIENTEFILIAL) e para a da empresa logada (GLOCLIENTEEMPRESA) — CL-D2. Enumerados como
/// código do GLOTIPOENUMERADO (Regra 19); null ou 0 = não informado (CL-D4). O comissionado não vem: só leitura (CL-D8).
/// </summary>
public record SalvarClienteDto
{
    // Cabeçalho (GLOCLIENTE)
    public int? IdCategoria { get; init; }
    public int? IdClienteConceito { get; init; }
    public string? CodigoAlternativo { get; init; }
    public string? InscricaoProdutor { get; init; }
    public bool Ativo { get; init; } = true;

    // 1 Informação
    public int? IdAreaVenda { get; init; }          // filial
    public int? IdRotaVenda { get; init; }          // filial
    public int? IdRotaEntrega { get; init; }        // filial
    public int? IdProjetos { get; init; }           // filial (PAR-58)
    public int? IdCondicaoPagamento { get; init; }  // empresa
    public int? IdMeioPublicidade { get; init; }    // empresa
    public int? IdTipoFrete { get; init; }          // grupo 18
    public bool EnviarCNDNFe { get; init; }
    public bool ObrigatorioReceberPedidoCompraB2B { get; init; }

    // 2 Financeiro
    public int? IdPortador { get; init; }           // filial
    public int? IdRotaCobranca { get; init; }       // filial
    public int? IdDiaSemanaCobranca { get; init; }  // grupo 163
    public DateTime? HoraCobranca { get; init; }
    public bool ItemFinanceiroPadrao { get; init; } = true;
    public int? IdImovel { get; init; }             // grupo 543
    public decimal? ValorAluguel { get; init; }
    public string? TipoOutraReceita { get; init; }
    public decimal? ValorOutraReceita { get; init; }

    // 6 Profissional
    public string? LocalTrabalho { get; init; }
    public string? TelefoneTrabalho { get; init; }
    public string? Profissao { get; init; }
    public DateTime? DataAdmissao { get; init; }
    public decimal? RendaMensal { get; init; }
}

/// <summary>
/// Leitura da aba Cliente (GET api/Entidade/{id}/cliente): os campos gravados — ou, sem cliente, os padrões de um
/// cliente novo (CL-01, CL-02) — e o que a tela precisa para travar e esconder campos.
/// </summary>
public record ClienteDadosDto : SalvarClienteDto
{
    /// <summary>O cliente já está gravado (GLOCLIENTE).</summary>
    public bool Existe { get; init; }
    /// <summary>Comissionado padrão da filial logada — só leitura (CL-D8, PX-32).</summary>
    public int? IdComissionado { get; init; }
    /// <summary>Os campos da filial podem ser editados: há a linha da filial logada, ou o servidor vai criá-la (CL-D3).</summary>
    public bool FilialEditavel { get; init; } = true;
    /// <summary>CL-D3: o cliente tem outras filiais, mas não a logada.</summary>
    public string? AvisoFilial { get; init; }
    /// <summary>CL-03 / PAR-04: o Conceito fica travado.</summary>
    public bool ConceitoTravado { get; init; }
    /// <summary>CL-08 / PAR-58: o Projeto aparece.</summary>
    public bool UsaProjeto { get; init; }

    // 8 Complemento (só leitura — CL-09)
    public int? IdUsuarioInclusao { get; init; }
    public DateTime? DataInclusao { get; init; }
    public DateTime? HoraInclusao { get; init; }
    public int? IdUsuarioAlteracao { get; init; }
    public DateTime? DataAlteracao { get; init; }
    public DateTime? HoraAlteracao { get; init; }
}

public record ClienteResponseDto(
    int IdCliente,
    string Nome,
    string? CodigoAlternativo,
    decimal? LimiteCredito,
    bool Ativo,
    string SituacaoSPC
);
