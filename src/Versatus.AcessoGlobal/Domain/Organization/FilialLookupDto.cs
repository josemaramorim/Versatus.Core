namespace Versatus.AcessoGlobal.Domain.Organization;

/// <summary>Uma filial no Lookup (código, empresa e nome da entidade, como a vwFilial) — spec_entidade_cliente_parte3 CL3-D3.</summary>
public record FilialLookupDto(int IdFilial, int IdEmpresa, string Nome);
