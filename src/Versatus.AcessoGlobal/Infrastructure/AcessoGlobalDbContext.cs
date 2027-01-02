using Microsoft.EntityFrameworkCore;
using Versatus.AcessoGlobal.Domain.Location;
using Versatus.AcessoGlobal.Domain.Organization;
using Versatus.AcessoGlobal.Domain.Classification;
using Versatus.AcessoGlobal.Domain.Entities;
using Versatus.AcessoGlobal.Domain.Security;
using Versatus.AcessoGlobal.Domain.Finance;
using Versatus.AcessoGlobal.Domain.Configuration;
using Versatus.AcessoGlobal.Domain.Commercial;

namespace Versatus.AcessoGlobal.Infrastructure;

/// <summary>
/// Contexto do Entity Framework Core para o módulo de Acesso Global.
/// </summary>
public class AcessoGlobalDbContext : DbContext
{
    public AcessoGlobalDbContext(DbContextOptions<AcessoGlobalDbContext> options)
        : base(options)
    {
    }

    protected AcessoGlobalDbContext(DbContextOptions options)
        : base(options)
    {
    }

    public DbSet<Pais> Paises => Set<Pais>();
    public DbSet<Estado> Estados => Set<Estado>();
    public DbSet<Cidade> Cidades => Set<Cidade>();
    public DbSet<Bairro> Bairros => Set<Bairro>();
    public DbSet<TipoLogradouro> TiposLogradouro => Set<TipoLogradouro>();
    public DbSet<TipoContato> TiposContato => Set<TipoContato>();
    public DbSet<Cnae> Cnaes => Set<Cnae>();
    public DbSet<TipoEspecificoEntidade> TiposEspecificoEntidade => Set<TipoEspecificoEntidade>();
    public DbSet<NaturezaJuridica> NaturezasJuridicas => Set<NaturezaJuridica>();
    public DbSet<GrauInstrucao> GrausInstrucao => Set<GrauInstrucao>();
    public DbSet<Endereco> Enderecos => Set<Endereco>();
    // Cadastros do papel Cliente — spec_cadastros_cliente_grade
    public DbSet<ClienteConceito> ClientesConceito => Set<ClienteConceito>();
    public DbSet<ClienteConceitoTipoFormaPagamento> ClientesConceitoTipoFormaPagamento => Set<ClienteConceitoTipoFormaPagamento>();
    public DbSet<TipoBem> TiposBem => Set<TipoBem>();
    public DbSet<MeioPublicidade> MeiosPublicidade => Set<MeioPublicidade>();
    public DbSet<AreaVenda> AreasVenda => Set<AreaVenda>();
    public DbSet<Rota> Rotas => Set<Rota>();
    public DbSet<Portador> Portadores => Set<Portador>();

    public DbSet<Grupo> Grupos => Set<Grupo>();
    public DbSet<Empresa> Empresas => Set<Empresa>();
    public DbSet<Filial> Filiais => Set<Filial>();

    public DbSet<CentroCusto> CentrosCusto => Set<CentroCusto>();
    public DbSet<Categoria> Categorias => Set<Categoria>();
    public DbSet<Classe> Classes => Set<Classe>();

    public DbSet<Entidade> Entidades => Set<Entidade>();
    public DbSet<DadosPessoaFisica> PessoasFisicas => Set<DadosPessoaFisica>();
    public DbSet<DadosPessoaJuridica> PessoasJuridicas => Set<DadosPessoaJuridica>();
    public DbSet<EntidadeEndereco> EntidadeEnderecos => Set<EntidadeEndereco>();
    public DbSet<EntidadeTelefone> EntidadeTelefones => Set<EntidadeTelefone>();
    public DbSet<EntidadeContato> EntidadeContatos => Set<EntidadeContato>();
    public DbSet<EntidadeJuridicaCnae> EntidadeJuridicaCnaes => Set<EntidadeJuridicaCnae>();
    public DbSet<EntidadeEmpresa> EntidadeEmpresas => Set<EntidadeEmpresa>();
    public DbSet<Cliente> Clientes => Set<Cliente>();
    public DbSet<ClienteFilial> ClientesFilial => Set<ClienteFilial>();   // spec_entidade_cliente_parte1
    public DbSet<UsuarioFilial> UsuariosFilial => Set<UsuarioFilial>();   // spec_entidade_cliente_parte3 (só leitura)
    public DbSet<ClienteEmpresa> ClientesEmpresa => Set<ClienteEmpresa>();
    public DbSet<ClienteCartao> ClientesCartao => Set<ClienteCartao>();
    public DbSet<ClienteReferencia> ClientesReferencia => Set<ClienteReferencia>();
    public DbSet<ClienteBem> ClientesBem => Set<ClienteBem>();
    public DbSet<ClienteParente> ClientesParente => Set<ClienteParente>();
    public DbSet<ClienteSocio> ClientesSocio => Set<ClienteSocio>();
    public DbSet<ClienteSpc> ClientesSpc => Set<ClienteSpc>();             // spec_entidade_cliente_parte4
    public DbSet<Representante> Representantes => Set<Representante>();     // spec_entidade_representante
    public DbSet<FornecedorRepresentante> FornecedoresRepresentante => Set<FornecedorRepresentante>();
    public DbSet<Fornecedor> Fornecedores => Set<Fornecedor>();
    public DbSet<Prospecto> Prospectos => Set<Prospecto>();             // spec_entidade_prospecto_outro_contador
    public DbSet<EntidadeOutro> EntidadesOutro => Set<EntidadeOutro>();
    public DbSet<Contador> Contadores => Set<Contador>();
    public DbSet<IntermediadorComercial> Intermediadores => Set<IntermediadorComercial>(); // spec_entidade_intermediador_agencia
    public DbSet<IntermediadorComercialFilial> IntermediadoresFilial => Set<IntermediadorComercialFilial>();
    public DbSet<Agencia> Agencias => Set<Agencia>();
    public DbSet<ContaBancariaAgencia> ContasBancariasAgencia => Set<ContaBancariaAgencia>();
    public DbSet<FornecedorConta> FornecedoresConta => Set<FornecedorConta>();
    public DbSet<Funcionario> Funcionarios => Set<Funcionario>();
    public DbSet<Transportadora> Transportadoras => Set<Transportadora>();

    public DbSet<Perfil> Perfis => Set<Perfil>();
    public DbSet<Usuario> Usuarios => Set<Usuario>();

    public DbSet<Banco> Bancos => Set<Banco>();
    public DbSet<FormaPagamento> FormasPagamento => Set<FormaPagamento>();
    public DbSet<FormaCobranca> FormasCobranca => Set<FormaCobranca>();
    public DbSet<GrupoCondicaoPagamento> GruposCondicaoPagamento => Set<GrupoCondicaoPagamento>();
    public DbSet<CondicaoPagamento> CondicoesPagamento => Set<CondicaoPagamento>();
    public DbSet<CondicaoPagtoRegra> CondicoesPagtoRegra => Set<CondicaoPagtoRegra>();

    public DbSet<SerieDocumento> SeriesDocumento => Set<SerieDocumento>();
    public DbSet<SerieDocumentoFilial> SeriesDocumentoFilial => Set<SerieDocumentoFilial>();
    public DbSet<Parametro> Parametros => Set<Parametro>();
    public DbSet<ParametroValor> ParametroValores => Set<ParametroValor>();
    public DbSet<TipoEnumerado> TiposEnumerados => Set<TipoEnumerado>();
    public DbSet<HistoricoPadrao> HistoricosPadrao => Set<HistoricoPadrao>();
    public DbSet<TipoDocumento> TiposDocumento => Set<TipoDocumento>();
    public DbSet<IndiceEconomico> IndicesEconomicos => Set<IndiceEconomico>();
    public DbSet<TipoComissao> TiposComissao => Set<TipoComissao>();
    public DbSet<TipoComissaoRegra> TiposComissaoRegra => Set<TipoComissaoRegra>();

    public DbSet<GloModulo> Modulos => Set<GloModulo>();
    public DbSet<GloMenu> Menus => Set<GloMenu>();
    public DbSet<GloMenuModulo> MenuModulos => Set<GloMenuModulo>();
    public DbSet<GloMenuMenu> MenuMenus => Set<GloMenuMenu>();
    public DbSet<GloMenuRotina> MenuRotinas => Set<GloMenuRotina>();
    public DbSet<GloRotina> Rotinas => Set<GloRotina>();
    public DbSet<GloFavorito> Favoritos => Set<GloFavorito>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        
        // Aplica todos os mapeamentos definidos neste assembly
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AcessoGlobalDbContext).Assembly);
    }

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        // Converte propriedades booleanas para short (smallint no SQL Server legado)
        configurationBuilder.Properties<bool>()
            .HaveConversion<short>();
    }
}
