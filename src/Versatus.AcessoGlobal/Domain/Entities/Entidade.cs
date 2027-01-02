using Versatus.AcessoGlobal.Domain.Location;

namespace Versatus.AcessoGlobal.Domain.Entities;

/// <summary>
/// Entidade base que representa uma Pessoa Física ou Jurídica e seus diversos papéis no sistema.
/// Origem: servidor/objeto de negócio/acesso.global/Entidade.cs (legado)
/// Tabela: GloEntidade
/// </summary>
public class Entidade
{
    public int IdEntidade { get; set; }
    public string Nome { get; set; } = string.Empty;
    public string? Email { get; set; }
    public string? EmailNFE { get; set; }
    public string? EmailFinanceiro { get; set; }
    public string? EmailVenda { get; set; }
    public string? EmailCompra { get; set; }
    public string? HomePage { get; set; }
    public string? Observacao { get; set; }
    public string? InscricaoEstadual { get; set; }
    public string? InscricaoMunicipal { get; set; }
    public string? InscricaoSuframa { get; set; }
    public bool Ativo { get; set; } = true;

    // Papéis (Roles) - Mantendo padrão booleano do legado
    public bool IsCliente { get; set; }
    public bool IsFornecedor { get; set; }
    public bool IsTransportadora { get; set; }
    public bool IsComissionado { get; set; }
    public bool IsAgenciaBancaria { get; set; }
    public bool IsInstituicaoFinanceira { get; set; }
    public bool IsFilial { get; set; }
    public bool IsFuncionario { get; set; }
    public bool IsObra { get; set; }
    public bool IsRepresentante { get; set; }
    public bool IsOutro { get; set; }
    public bool IsProspecto { get; set; }
    public bool IsContador { get; set; }
    public bool IsAluno { get; set; }
    public bool IsProfessor { get; set; }
    public bool IsIntermediadorComercial { get; set; }

    /// <summary>
    /// Aviso do parâmetro CpfCnpjObrigatorio = "Avisar e deixar seguir" (legado: Entidade.MensagemValidacaoCpfCnpj,
    /// preenchido em EntidadeFisica/EntidadeJuridica.Validate). Não é coluna; a tela mostra depois de gravar.
    /// </summary>
    public string? MensagemValidacaoCpfCnpj { get; set; }

    /// <summary>
    /// Aviso do parâmetro TipoBloqueioCpfCnpjDuplicado = "Avisar" (legado: Entidade.AvisoBloqueioCpfCnpj): a lista
    /// das entidades com o mesmo CPF/CNPJ. Não é coluna; a tela mostra depois de gravar (spec_entidade_parametros EP-01).
    /// </summary>
    public string? AvisoBloqueioCpfCnpj { get; set; }

    /// <summary>
    /// VAL-EN-13 (spec_entidade_enderecos): aviso do parâmetro AcaoBairroEntidade em Avisar ou sem valor (legado:
    /// Entidade.AvisoBairro). Não é coluna.
    /// </summary>
    public string? AvisoBairro { get; set; }

    /// <summary>
    /// VAL-DG-06 (spec_entidade_dados_gerais): aviso do parâmetro TipoValidacaoInscricaoEstadual = Avisar (legado:
    /// Entidade.MensagemValidacaoIE). Não é coluna.
    /// </summary>
    public string? MensagemValidacaoIE { get; set; }

    /// <summary>Aviso do tipo específico vazio (PAR-52/53/54 = Avisar, VAL-TE-03). Não é coluna.</summary>
    public string? AvisoTipoEspecifico { get; set; }

    /// <summary>Aviso da jurídica contadora sem nome ou CPF do contador (OP-CT-02, PC-D5). Não é coluna.</summary>
    public string? AvisoContador { get; set; }

    /// <summary>Aviso da agência sem dígito (OP-AG-02, IA-D4). Não é coluna.</summary>
    public string? AvisoAgencia { get; set; }

    public int? IdTipoEspecificoEntidade { get; set; } // IDGLOTIPOESPECIFICOENTIDADE (PX-23, RV-39b)

    public int? IdNaturezaJuridica { get; set; } // IDGLONATUREZAJURIDICA (PX-24)
    public bool AnexarBoletoEmailNfe { get; set; }

    public EntidadeTipoPessoa TipoPessoa { get; set; }
    public IndicadorContribuinteICMS ContribuinteICMS { get; set; }
    public StatusCnpjCpf? StatusCnpjCpf { get; set; } // 0 no banco = não informado (o legado grava 0)
    public int IdTipoPlataforma { get; set; } = 1309;

    // Relacionamentos 1:1 (Complementares)
    public DadosPessoaFisica? PessoaFisica { get; set; }
    public DadosPessoaJuridica? PessoaJuridica { get; set; }

    // Relacionamentos 1:N
    private readonly List<EntidadeEndereco> _enderecos = [];
    public IReadOnlyList<EntidadeEndereco> Enderecos => _enderecos.AsReadOnly();
    private readonly List<EntidadeTelefone> _telefones = [];
    public IReadOnlyList<EntidadeTelefone> Telefones => _telefones.AsReadOnly();
    private readonly List<EntidadeContato> _contatos = [];
    public IReadOnlyList<EntidadeContato> Contatos => _contatos.AsReadOnly();
    private readonly List<EntidadeEmpresa> _empresas = [];
    public IReadOnlyList<EntidadeEmpresa> Empresas => _empresas.AsReadOnly();

    // Auditoria
    public int IdUsuarioInclusao { get; set; }
    public DateTime DataInclusao { get; set; }
    public DateTime HoraInclusao { get; set; }
    public int? IdUsuarioAlteracao { get; set; }
    public DateTime? DataAlteracao { get; set; }
    public DateTime? HoraAlteracao { get; set; }

    public void AdicionarEndereco(EntidadeEndereco endereco)
    {
        ArgumentNullException.ThrowIfNull(endereco);
        _enderecos.Add(endereco);
    }

    /// <summary>Troca a lista de endereços pela gravada (OP-EN-12, spec_entidade_enderecos).</summary>
    public void DefinirEnderecos(IEnumerable<EntidadeEndereco> enderecos)
    {
        ArgumentNullException.ThrowIfNull(enderecos);
        _enderecos.Clear();
        _enderecos.AddRange(enderecos);
    }

    /// <summary>Troca a lista de telefones pela gravada (OP-TE-03, spec_entidade_telefones_contatos).</summary>
    public void DefinirTelefones(IEnumerable<EntidadeTelefone> telefones)
    {
        ArgumentNullException.ThrowIfNull(telefones);
        _telefones.Clear();
        _telefones.AddRange(telefones);
    }

    /// <summary>Troca a lista de empresas pela gravada (OP-EE-01/02, spec_entidade_cnaes_empresas).</summary>
    public void DefinirEmpresas(IEnumerable<EntidadeEmpresa> empresas)
    {
        ArgumentNullException.ThrowIfNull(empresas);
        _empresas.Clear();
        _empresas.AddRange(empresas);
    }

    /// <summary>Troca a lista de contatos pela gravada (OP-CO-03, spec_entidade_telefones_contatos).</summary>
    public void DefinirContatos(IEnumerable<EntidadeContato> contatos)
    {
        ArgumentNullException.ThrowIfNull(contatos);
        _contatos.Clear();
        _contatos.AddRange(contatos);
    }
}
