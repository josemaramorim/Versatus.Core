using Microsoft.Extensions.DependencyInjection;
using Versatus.GestaoFinanceira.Application.Bases;
using Versatus.GestaoFinanceira.Application.Handlers.Documentos;
using Versatus.GestaoFinanceira.Application.Handlers.Movimentos;
using Versatus.GestaoFinanceira.Application.Handlers.Periodo;
using Versatus.GestaoFinanceira.Application.Ports;
using Versatus.GestaoFinanceira.Application.Services;
using Versatus.GestaoFinanceira.Domain.Repositories;
using Versatus.GestaoFinanceira.Domain.Services;
using Versatus.GestaoFinanceira.Infrastructure.Repositories;

namespace Versatus.GestaoFinanceira.DependencyInjection;

public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Registra repositórios e serviços de domínio do módulo Gestão Financeira.
    /// Preenchido incrementalmente pelas tarefas de serviço de cada épico (E?-T05…).
    /// </summary>
    public static IServiceCollection AddGestaoFinanceira(this IServiceCollection services)
    {
        // E3 — Caixa e Banco (E3-T05)
        services.AddScoped<ICaixaBancoRepository, CaixaBancoRepository>();
        services.AddScoped<IContaBancariaRepository, ContaBancariaRepository>();
        services.AddScoped<ICobradorRepository, CobradorRepository>();
        services.AddScoped<IInstituicaoFinanceiraConsulta, InstituicaoFinanceiraConsulta>();
        services.AddScoped<IDominioFinanceiroConsulta, DominioFinanceiroConsulta>(); // sobre as entidades do E2 desde o E2-T04
        services.AddScoped<ICaixaBancoService, CaixaBancoService>();
        services.AddScoped<IContaBancariaService, ContaBancariaService>();
        services.AddScoped<ICobradorService, CobradorService>();

        // E5 — cadastro do item financeiro (E5-T04a)
        services.AddScoped<IItemFinanceiroRepository, ItemFinanceiroRepository>();
        services.AddScoped<IItemFinanceiroConsulta, ItemFinanceiroConsulta>();
        services.AddScoped<IItemFinanceiroService, ItemFinanceiroService>();

        // E5 — núcleo do movimento (E5-T04b1)
        services.AddScoped<IMovimentoFinanceiroRepository, MovimentoFinanceiroRepository>();
        services.AddScoped<IMovimentoCadastroConsulta, MovimentoCadastroConsulta>();
        services.AddScoped<IFormaPagamentoCadastroConsulta, FormaPagamentoCadastroConsulta>();   // E5-T04c1
        services.AddScoped<IRateioMovimentoPorta, RateioMovimentoPendente>(); // pendente até o rateio do MOD-02 (D2)
        services.AddScoped<MovimentoFinanceiroService>();
        services.AddScoped<IMovimentoFinanceiroListaConsulta, MovimentoFinanceiroListaConsulta>();   // E5-T07a
        services.AddScoped<IMovimentoFinanceiroConsultaService, MovimentoFinanceiroConsultaService>();
        services.AddScoped<FormaPagamentoMovService>();   // E5-T04c1
        services.AddScoped<FormaPagamentoMovListaService>();   // E5-T04c2
        services.AddScoped<TransferenciaContasService>();      // E5-T04d1
        services.AddScoped<ITransferenciaCadastroConsulta, TransferenciaCadastroConsulta>(); // E5-T04d2
        services.AddScoped<TransferenciaContasPadraoService>(); // E5-T04d2
        // E5 — gravação do saldo do caixa/banco + recálculo (E5-T06a)
        services.AddScoped<ISaldoCaixaBancoGravacao, SaldoCaixaBancoGravacao>();
        services.AddScoped<SaldoCaixaBancoPersistencia>();
        services.AddScoped<RecalcularSaldoCaixaBancoHandler>();
        services.AddScoped<MovimentoFinanceiroPersistencia>();   // E5-T06b
        services.AddScoped<IncluirMovimentoHandler>();
        services.AddScoped<AlterarMovimentoHandler>();
        services.AddScoped<ExcluirMovimentoHandler>();
        services.AddScoped<ConciliarMovimentoHandler>();     // E5-T06c
        services.AddScoped<TransferirHandler>();
        services.AddScoped<ConciliacaoBancariaService>();
        services.AddScoped<ConciliacaoTotaisService>();        // E5-T07b

        // E3 — listas de consulta da tela Caixa/Banco (E3-T07)
        services.AddScoped<ILookupFinanceiroConsulta, LookupFinanceiroConsulta>();
        services.AddScoped<ILookupFinanceiroService, LookupFinanceiroService>();

        // E3 — saldos e conversão por índice (E3-T09)
        services.AddScoped<ISaldoCaixaBancoRepository, SaldoCaixaBancoRepository>();
        services.AddScoped<ISaldoCalculadora, SaldoCalculadora>();
        services.AddScoped<IIndiceEconomicoConsulta, IndiceEconomicoConsulta>();
        services.AddScoped<ICalendarioConsulta, CalendarioConsulta>();
        services.AddScoped<IConversorIndiceService, ConversorIndiceService>();

        // E2 — Domínio e Período (E2-T04)
        services.AddScoped<IDominioRepository, DominioRepository>();
        services.AddScoped<IPerfilDominioConsulta, PerfilDominioConsulta>();
        services.AddScoped<IPeriodosAbertosService, PeriodosAbertosService>();
        services.AddScoped<IDominioService, DominioService>();

        // E2 — operações de período (E2-T05). E5 (movimento financeiro) e E9 (cheques) entram por porta
        // com implementação "pendente" que recusa a operação até o épico dono (decisão D4).
        services.AddScoped<IDominioPeriodoRepository, DominioPeriodoRepository>();
        services.AddScoped<IOperacaoCaixaConsulta, OperacaoCaixaConsulta>();
        services.AddScoped<IParametroFinanceiroEscrita, ParametroFinanceiroEscrita>();
        services.AddScoped<IResumoFormaPagtoConsulta, ResumoFormaPagtoConsulta>();
        services.AddScoped<IGeradorMovimentoPeriodo, GeradorMovimentoPeriodo>();         // E5-T06b (OP-E5-16)
        services.AddScoped<IChequePeriodoPorta, ChequePeriodoPendente>();                // até o E9
        services.AddScoped<DominioPeriodoLactoService>();
        services.AddScoped<DominioPeriodoFormaPagtoService>();
        services.AddScoped<FechamentoPeriodoService>();

        // E2 — recálculo do saldo do domínio (E2-T08, OP-E2-16)
        services.AddScoped<IRecalculoSaldoDominioConsulta, RecalculoSaldoDominioConsulta>();
        services.AddScoped<SaldoDominioService>();
        services.AddScoped<AbrirPeriodoHandler>();
        services.AddScoped<FecharPeriodoHandler>();
        services.AddScoped<SuprimentoDinheiroHandler>();
        services.AddScoped<AbrirDominioPadraoHandler>();
        services.AddScoped<FecharDominioPadraoHandler>();

        // E4 — consultas de documento/parcela (E4-T05a, OP-E4-27)
        services.AddScoped<IDocumentoRepository, DocumentoRepository>();
        services.AddScoped<IDocumentoService, DocumentoService>();

        // E4 — portas e validações cross-módulo do documento (E4-T05b)
        services.AddScoped<IDataBloqueioPorta, DataBloqueioConsulta>();
        services.AddScoped<ICadastroDocumentoConsulta, CadastroDocumentoConsulta>();
        services.AddScoped<IRateioTributoPorta, RateioTributoPendente>();          // até o rateio do MOD-02
        services.AddScoped<IComissaoDocumentoPorta, ComissaoDocumentoPendente>();  // até a comissão do MOD-02
        services.AddScoped<DocumentoPersistencia>();

        // E4 — validações de vencimento/número/valor da parcela do documento (E4-T05c)
        services.AddScoped<DocumentoGeracaoParcelasService>();

        // E4 — incluir e alterar documento (E4-T07a1, OP-E4-01)
        services.AddScoped<IRateioDocumentoPorta, RateioDocumentoPendente>();       // até o rateio do MOD-02
        services.AddScoped<IComissaoGravacaoPorta, ComissaoGravacaoPendente>();     // até a comissão do MOD-02
        services.AddScoped<IncluirDocumentoHandler>();
        services.AddScoped<AlterarDocumentoHandler>();

        // E4 — excluir e cancelar documento (E4-T07b, OP-E4-02/10)
        services.AddScoped<ExcluirDocumentoHandler>();
        services.AddScoped<CancelarDocumentoHandler>();
        services.AddScoped<IImagemBoletoParcelaPorta, ImagemBoletoParcelaSql>();
        services.AddScoped<DocumentoManutencaoService>();
        services.AddScoped<ManutencaoDocumentoHandler>();

        return services;
    }
}
