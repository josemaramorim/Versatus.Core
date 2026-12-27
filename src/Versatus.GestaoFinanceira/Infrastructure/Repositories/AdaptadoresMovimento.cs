using Microsoft.EntityFrameworkCore;
using Versatus.Framework.Context;
using Versatus.Framework.Validation;
using Versatus.GestaoFinanceira.Application.Ports;
using Versatus.GestaoFinanceira.Domain.Movimentos;
using Versatus.SharedKernel.Enums;

namespace Versatus.GestaoFinanceira.Infrastructure.Repositories;

// Adapters SQL só leitura das portas do movimento (E5-T04b1). Tabelas do MOD-02 lidas por referência (int):
// GLOOPERACAO (IDGLOTIPOOPERACAO), GLOOPERACAOCAIXA / GLOOPERACAOBANCO (operação padrão de caixa/banco),
// GLOOPERACAOFILIAL (IDGLOREGRARATEIO), GLOHISTORICOPADRAO (TEXTOPADRAO), GLOENTIDADE (papéis), GLOFORMAPAGAMENTO.
public class MovimentoCadastroConsulta(GestaoFinanceiraReadDbContext readContext, IContextoExecucao contexto) : IMovimentoCadastroConsulta
{
    // EntidadeTipo (geral/tipoenumerado.cs:28-90), na ordem de Entidade.GetTipoEntidade.
    private const int Fornecedor = 5, Cliente = 6, Funcionario = 7, Agencia = 8, InstituicaoFinanceira = 207, Transportadora = 100,
        Comissionado = 208, Obra = 688, Representante = 689, Outros = 690, Prospecto = 719, Contador = 763, Aluno = 1336,
        Professor = 1387, IntermediadorComercial = 1810;

    private sealed record OperacaoLinha(int IdOperacao, int IdTipoOperacao, int? CaixaIdNatureza, int? CaixaIdHistorico, short? CaixaLancaEntidade,
        int? CaixaTipoEntidade, int? CaixaNaturezaEntidade, short? CaixaAdiantamento, int? BancoIdNatureza, int? BancoIdHistorico,
        short? BancoLancaEntidade, int? BancoTipoEntidade, int? BancoNaturezaEntidade, short? BancoAdiantamento, short? Cheque,
        short? ContaInvestimento, short? LancaConciliado, int Regras);

    private sealed record EntidadeLinha(short Fornecedor, short Cliente, short Funcionario, short AgenciaBancaria, short InstituicaoFinanceira,
        short Transportadora, short Comissionado, short Obra, short Representante, short Outro, short Prospecto, short Contador,
        short Aluno, short Professor, short IntermediadorComercial);

    public async Task<OperacaoMovimentoInfo?> ObterOperacaoAsync(int idOperacao, CancellationToken cancellationToken = default)
    {
        var filial = contexto.IdFilial;
        var l = (await readContext.Database.SqlQuery<OperacaoLinha>($"""
            SELECT O.IDGLOOPERACAO AS IdOperacao, O.IDGLOTIPOOPERACAO AS IdTipoOperacao,
                   C.IDNATUREZA AS CaixaIdNatureza, C.IDGLOHISTORICOPADRAO AS CaixaIdHistorico, C.LANCAMOVTOENTIDADE AS CaixaLancaEntidade,
                   C.IDTIPOENTIDADE AS CaixaTipoEntidade, C.IDNATUREZAMOVTOENTIDADE AS CaixaNaturezaEntidade, C.ADIANTAMENTO AS CaixaAdiantamento,
                   B.IDNATUREZA AS BancoIdNatureza, B.IDGLOHISTORICOPADRAO AS BancoIdHistorico, B.LANCAMOVTOENTIDADE AS BancoLancaEntidade,
                   B.IDTIPOENTIDADE AS BancoTipoEntidade, B.IDNATUREZAMOVTOENTIDADE AS BancoNaturezaEntidade, B.ADIANTAMENTO AS BancoAdiantamento,
                   B.CHEQUE AS Cheque, B.CONTAINVESTIMENTO AS ContaInvestimento, B.LANCACONCILIADO AS LancaConciliado,
                   (SELECT COUNT(*) FROM GLOOPERACAOFILIAL F WHERE F.IDGLOOPERACAO = O.IDGLOOPERACAO AND F.IDGLOFILIAL = {filial}
                       AND F.IDGLOREGRARATEIO IS NOT NULL) AS Regras
            FROM GLOOPERACAO O
            LEFT JOIN GLOOPERACAOCAIXA C ON C.IDGLOOPERACAO = O.IDGLOOPERACAO
            LEFT JOIN GLOOPERACAOBANCO B ON B.IDGLOOPERACAO = O.IDGLOOPERACAO
            WHERE O.IDGLOOPERACAO = {idOperacao}
            """).ToListAsync(cancellationToken)).FirstOrDefault();
        if (l is null)
            return null;

        // OperacaoPadrao é a linha do tipo da operação (Operacao.RetornarOperacaoPadrao).
        var banco = l.IdTipoOperacao == (int)OperacaoTipo.Banco;
        var caixa = l.IdTipoOperacao == (int)OperacaoTipo.Caixa;
        var possui = (caixa && l.CaixaIdHistorico is not null) || (banco && l.BancoIdHistorico is not null);
        var idHistorico = caixa ? l.CaixaIdHistorico : banco ? l.BancoIdHistorico : null;

        string? texto = null;
        if (possui && idHistorico is { } h)
            texto = (await readContext.Database.SqlQuery<string>($"""
                SELECT TEXTOPADRAO AS Value FROM GLOHISTORICOPADRAO WHERE IDGLOHISTORICOPADRAO = {h}
                """).ToListAsync(cancellationToken)).FirstOrDefault();

        return new OperacaoMovimentoInfo(
            l.IdOperacao, l.IdTipoOperacao, possui,
            (NaturezaTipo?)(caixa ? l.CaixaIdNatureza : banco ? l.BancoIdNatureza : null),
            texto,
            (caixa ? l.CaixaLancaEntidade : banco ? l.BancoLancaEntidade : null) is { } lanca && lanca != 0,
            caixa ? l.CaixaTipoEntidade : banco ? l.BancoTipoEntidade : null,
            (NaturezaTipo?)(caixa ? l.CaixaNaturezaEntidade : banco ? l.BancoNaturezaEntidade : null),
            (caixa ? l.CaixaAdiantamento : banco ? l.BancoAdiantamento : null) is { } adto && adto != 0,
            banco && (l.Cheque ?? 0) != 0,
            banco && (l.ContaInvestimento ?? 0) != 0,
            banco && (l.LancaConciliado ?? 0) != 0,
            l.Regras > 0);
    }

    public async Task<IReadOnlyList<int>> ListarTiposDaEntidadeAsync(int idEntidade, CancellationToken cancellationToken = default)
    {
        var e = (await readContext.Database.SqlQuery<EntidadeLinha>($"""
            SELECT FORNECEDOR AS Fornecedor, CLIENTE AS Cliente, FUNCIONARIO AS Funcionario, AGENCIABANCARIA AS AgenciaBancaria,
                   INSTITUICAOFINANCEIRA AS InstituicaoFinanceira, TRANSPORTADORA AS Transportadora, COMISSIONADO AS Comissionado,
                   OBRA AS Obra, REPRESENTANTE AS Representante, OUTRO AS Outro, PROSPECTO AS Prospecto, CONTADOR AS Contador,
                   ALUNO AS Aluno, PROFESSOR AS Professor, INTERMEDIADORCOMERCIAL AS IntermediadorComercial
            FROM GLOENTIDADE WHERE IDGLOENTIDADE = {idEntidade}
            """).ToListAsync(cancellationToken)).FirstOrDefault();
        if (e is null)
            return [];

        var l = new List<int>();
        if (e.Fornecedor != 0) l.Add(Fornecedor);
        if (e.Cliente != 0) l.Add(Cliente);
        if (e.Funcionario != 0) l.Add(Funcionario);
        if (e.AgenciaBancaria != 0) l.Add(Agencia);
        if (e.InstituicaoFinanceira != 0) l.Add(InstituicaoFinanceira);
        if (e.Transportadora != 0) l.Add(Transportadora);
        if (e.Comissionado != 0) l.Add(Comissionado);
        if (e.Obra != 0) l.Add(Obra);
        if (e.Representante != 0) l.Add(Representante);
        if (e.Outro != 0) l.Add(Outros);
        if (e.Prospecto != 0) l.Add(Prospecto);
        if (e.Contador != 0) l.Add(Contador);
        if (e.Aluno != 0) l.Add(Aluno);
        if (e.Professor != 0) l.Add(Professor);
        if (e.IntermediadorComercial != 0) l.Add(IntermediadorComercial);
        return l;
    }

    public async Task<bool> ExisteFormaPagamentoDoTipoAsync(FormaPagtoTipo tipo, CancellationToken cancellationToken = default)
        => (await readContext.Database.SqlQuery<int>($"""
            SELECT COUNT(*) AS Value FROM GLOFORMAPAGAMENTO WHERE IDTIPOFORMAPAGAMENTO = {(int)tipo}
            """).ToListAsync(cancellationToken)).FirstOrDefault() > 0;

    public async Task<bool> CaixaBancoVinculadoUsuarioAsync(int idCaixaBanco, int idUsuario, CancellationToken cancellationToken = default)
    {
        var filial = contexto.IdFilial;
        var usuarios = await readContext.Database.SqlQuery<string?>($"""
            SELECT VWLCAIXABANCOUSUARIO.USUARIO AS Value FROM VWLCAIXABANCOUSUARIO
            WHERE VWLCAIXABANCOUSUARIO.IDGLOFILIAL = {filial} AND VWLCAIXABANCOUSUARIO.IDFINCAIXABANCO = {idCaixaBanco}
            """).ToListAsync(cancellationToken);
        var usuarioLogado = $"|{idUsuario}|";
        return usuarios.Any(u => !string.IsNullOrEmpty(u) && u.Contains(usuarioLogado, StringComparison.Ordinal));
    }

    public async Task<bool> UsuarioLiberadoAsync(int idUsuario, CancellationToken cancellationToken = default)
    {
        if (idUsuario == UsuarioMaster)
            return true;
        var nomes = await readContext.Database.SqlQuery<string?>($"""
            SELECT NOMEACESSO AS Value FROM GLOUSUARIO WHERE IDGLOUSUARIO = {idUsuario}
            """).ToListAsync(cancellationToken);
        return nomes.Any(n => string.Equals(n, SuporteVersatusUsuario, StringComparison.OrdinalIgnoreCase));
    }

    public async Task<ChequeEmitidoMovimentoInfo?> ObterChequeEmitidoAsync(int idChequeEmitidoMovto, CancellationToken cancellationToken = default)
    {
        var filial = contexto.IdFilial;
        var l = await readContext.Database.SqlQuery<ChequeEmitidoLinha>($"""
            SELECT C.CHEQUE AS Cheque, T.VENCIMENTO AS DataVencimento, T.NOMINAL AS Nominal
            FROM FINCHEQUEEMITIDOMOVTO C
            LEFT JOIN FINTALAOCHEQUE T ON T.IDGLOFILIAL = C.IDGLOFILIAL AND T.IDFINCAIXABANCO = C.IDFINCAIXABANCO AND T.CHEQUE = C.CHEQUE
            WHERE C.IDGLOFILIAL = {filial} AND C.IDFINCHEQUEEMITIDOMOVTO = {idChequeEmitidoMovto}
            """).ToListAsync(cancellationToken);
        return l.Count == 0 ? null : new ChequeEmitidoMovimentoInfo(l[0].Cheque, l[0].DataVencimento, l[0].Nominal);
    }

    /// <summary>Funcoes.UsuarioMaster e Funcoes.SuporteVersatusUsuario (geral/Funcoes.cs:31-32).</summary>
    public const int UsuarioMaster = 1;
    public const string SuporteVersatusUsuario = "SUPORTEVERSATUS";

    private sealed record ChequeEmitidoLinha(int Cheque, DateTime? DataVencimento, string? Nominal);
}

/// <summary>
/// Pendente até o rateio do MOD-02 migrar (CLR-01, D2). VAL-E5-20 só com origem CaixaBanco: recusa quando a operação
/// tem regra de rateio na filial ou o rateio foi informado; sem isso o movimento segue sem rateio.
/// </summary>
public class RateioMovimentoPendente : IRateioMovimentoPorta
{
    public const string MensagemRegra = "A operação {0} tem regra de rateio: gerar o rateio do movimento depende do rateio do MOD-02, ainda não migrado.";
    public const string MensagemRateioInformado = "Gravar o rateio do movimento depende do rateio do MOD-02, ainda não migrado.";

    public Task<ValidationResult> ValidarAsync(MovimentoFinanceiro movimento, OperacaoMovimentoInfo? operacao, bool rateioInformado,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(movimento);

        if (movimento.IdProcessoOrigem != ProcessoOrigem.CaixaBanco)
            return Task.FromResult(ValidationResult.Ok());

        if (rateioInformado)
            return Task.FromResult(ValidationResult.Fail(new ValidationError("Rateio", MensagemRateioInformado)));

        return Task.FromResult(operacao is { TemRegraRateio: true }
            ? ValidationResult.Fail(new ValidationError(nameof(MovimentoFinanceiro.IdOperacao), string.Format(MensagemRegra, operacao.IdOperacao)))
            : ValidationResult.Ok());
    }
}
