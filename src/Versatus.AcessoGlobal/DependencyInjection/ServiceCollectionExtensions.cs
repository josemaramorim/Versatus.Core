using Microsoft.Extensions.DependencyInjection;
using Versatus.AcessoGlobal.Domain.Repositories;
using Versatus.AcessoGlobal.Domain.Services;
using Versatus.AcessoGlobal.Infrastructure.Repositories;

namespace Versatus.AcessoGlobal.DependencyInjection;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddAcessoGlobal(this IServiceCollection services)
    {
        // Repositories
        services.AddScoped<IEntidadeRepository, EntidadeRepository>();
        services.AddScoped<IClienteRepository, ClienteRepository>();
        services.AddScoped<IFornecedorRepository, FornecedorRepository>();
        services.AddScoped<IFuncionarioRepository, FuncionarioRepository>();
        services.AddScoped<ITransportadoraRepository, TransportadoraRepository>();
        services.AddScoped<IUsuarioRepository, UsuarioRepository>();
        services.AddScoped<IParametroRepository, ParametroRepository>();
        services.AddScoped<ILocalizacaoRepository, LocalizacaoRepository>();
        services.AddScoped<IOrganizacaoRepository, OrganizacaoRepository>();
        services.AddScoped<ITabelaReferencias, TabelaReferencias>();
        services.AddScoped<IIndiceEconomicoValores, IndiceEconomicoValores>();
        services.AddScoped<IEntidadeEmpresaAcesso, EntidadeEmpresaAcesso>();
        services.AddScoped<IHistoricoPadraoReferencias, HistoricoPadraoReferencias>();


        // Domain Services
        services.AddScoped<IEntidadeService, EntidadeService>();
        // Endereços da Entidade — docs/spec_entidade_enderecos.md (EN-D4: troca o EnderecoService antigo)
        services.AddScoped<IEnderecoUsoVenda, Versatus.AcessoGlobal.Infrastructure.EnderecoUsoVendaSqlServer>();
        services.AddScoped<EntidadeEnderecoService>();
        // Telefones e contatos da Entidade — docs/spec_entidade_telefones_contatos.md
        services.AddScoped<EntidadeTelefoneContatoService>();
        services.AddScoped<EntidadeCnaeEmpresaService>();
        services.AddScoped<EntidadeClienteService>(); // spec_entidade_cliente_parte1
        services.AddScoped<EntidadeRepresentanteService>(); // spec_entidade_representante
        services.AddScoped<EntidadePapeisSimplesService>(); // spec_entidade_prospecto_outro_contador
        services.AddScoped<EntidadeFornecedorService>(); // spec_entidade_fornecedor_parte1
        services.AddScoped<IClienteSpcService, ClienteSpcService>(); // spec_entidade_cliente_parte4
        services.AddScoped<IProjetoConsulta, ProjetoConsultaSqlServer>();
        services.AddScoped<IAutenticacaoService, AutenticacaoService>();
        services.AddScoped<IClienteService, ClienteService>();
        services.AddScoped<IFornecedorService, FornecedorService>();
        services.AddScoped<IFuncionarioService, FuncionarioService>();
        services.AddScoped<ITransportadoraService, TransportadoraService>();
        services.AddScoped<IParametroService, ParametroService>();
        services.AddScoped<ILocalizacaoService, LocalizacaoService>();
        services.AddScoped<IFinanceiroService, FinanceiroService>();
        services.AddScoped<IOrganizacaoService, OrganizacaoService>();
        services.AddScoped<ICondicaoPagamentoService, CondicaoPagamentoService>();
        services.AddScoped<IHistoricoPadraoService, HistoricoPadraoService>();
        // Cadastros dinâmicos — docs/spec_cadastro_dinamico.md
        services.AddScoped<IViolacaoChaveEstrangeira, Versatus.AcessoGlobal.Infrastructure.ViolacaoChaveEstrangeiraSqlServer>();
        services.AddScoped<IPaisService, PaisService>();
        services.AddScoped<IEstadoService, EstadoService>();
        services.AddScoped<ITipoLogradouroService, TipoLogradouroService>();
        services.AddScoped<ITipoContatoService, TipoContatoService>();
        services.AddScoped<ICnaeService, CnaeService>();
        services.AddScoped<ITipoEspecificoEntidadeService, TipoEspecificoEntidadeService>();
        services.AddScoped<INaturezaJuridicaService, NaturezaJuridicaService>();
        services.AddScoped<IGrauInstrucaoService, GrauInstrucaoService>();
        // Cadastros do papel Cliente — spec_cadastros_cliente_grade
        services.AddScoped<IComissionadoConsulta, ComissionadoConsultaSqlServer>();
        services.AddScoped<IClienteConceitoService, ClienteConceitoService>();
        services.AddScoped<ITipoBemService, TipoBemService>();
        services.AddScoped<IMeioPublicidadeService, MeioPublicidadeService>();
        services.AddScoped<IAreaVendaService, AreaVendaService>();
        services.AddScoped<IRotaService, RotaService>();
        services.AddScoped<IPortadorService, PortadorService>();
        services.AddScoped<ICategoriaUso, CategoriaUsoSqlServer>();
        services.AddScoped<ICategoriaService, CategoriaService>();
        services.AddScoped<CidadeService>();
        services.AddScoped<ICidadeService>(sp => sp.GetRequiredService<CidadeService>());
        services.AddScoped<BairroService>();
        services.AddScoped<IBairroService>(sp => sp.GetRequiredService<BairroService>());
        services.AddScoped<CadastroCidadeBairroService>();                                          // RV-38a2
        services.AddScoped<ITipoDocumentoService, TipoDocumentoService>();
        services.AddScoped<IIndiceEconomicoService, IndiceEconomicoService>();
        services.AddScoped<TipoComissaoService>();
        services.AddScoped<IMenuService, MenuService>();

        return services;
    }
}
