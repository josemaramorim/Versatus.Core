namespace Versatus.AcessoGlobal.Domain.Location;

/// <summary>
/// GLOENDERECO — base de CEP do legado (Endereco.cs, servidor/objeto de negócio/acesso.global). Só leitura: o legado não
/// tem tela para ela (spec_entidade_enderecos EN-D2). Latitude, longitude, sistema e chave não são usados pela Entidade.
/// </summary>
public class Endereco
{
    public int IdEndereco { get; set; }
    public int? IdCidade { get; set; }
    public int? IdBairroInicial { get; set; }
    public int? IdBairroFinal { get; set; }
    public int? IdTipoLogradouro { get; set; }
    public string? Cep { get; set; }
    public string? Logradouro { get; set; }
    public string? Complemento { get; set; }
}
