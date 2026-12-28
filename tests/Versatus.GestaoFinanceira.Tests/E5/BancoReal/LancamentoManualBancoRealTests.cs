using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Versatus.GestaoFinanceira.Application.Ports;
using Versatus.GestaoFinanceira.Infrastructure.Repositories;
using Versatus.SharedKernel.Enums;

namespace Versatus.GestaoFinanceira.Tests.E5.BancoReal;

// Cobre (E5-T09a): as consultas novas do lançamento manual no SQL Server de dev — o vínculo do caixa com o usuário
// (VWLCAIXABANCOUSUARIO.USUARIO, FM-B3), o usuário liberado (GLOUSUARIO.NOMEACESSO) e o cheque emitido da aba Cheque
// (FINCHEQUEEMITIDOMOVTO + FINTALAOCHEQUE, DÚVIDA-FM2). As linhas de cheque são gravadas dentro da transação externa da
// classe, sempre desfeita no fim.
public sealed partial class MovimentoHandlersBancoRealTests
{
    private MovimentoCadastroConsulta CadastroMovimento() => new(_leitura, _contexto.Object);

    [Fact]
    public async Task Vinculo_do_caixa_com_o_usuario_segue_a_coluna_usuario_da_view()
    {
        var usuarios = await _leitura.Database.SqlQuery<string?>(
            $"SELECT USUARIO AS Value FROM VWLCAIXABANCOUSUARIO WHERE IDGLOFILIAL = {Filial} AND IDFINCAIXABANCO = {Caixa}").ToListAsync();
        var esperado = usuarios.Any(u => !string.IsNullOrEmpty(u) && u.Contains($"|{Usuario}|", StringComparison.Ordinal));

        (await CadastroMovimento().CaixaBancoVinculadoUsuarioAsync(Caixa, Usuario)).Should().Be(esperado);
        (await CadastroMovimento().CaixaBancoVinculadoUsuarioAsync(-1, Usuario)).Should().BeFalse();
    }

    [Fact]
    public async Task Usuario_liberado_e_o_master_ou_o_suporte()
    {
        (await CadastroMovimento().UsuarioLiberadoAsync(MovimentoCadastroConsulta.UsuarioMaster)).Should().BeTrue();

        var outros = await _leitura.Database.SqlQuery<UsuarioLinha>(
            $"SELECT TOP 5 IDGLOUSUARIO AS Id, NOMEACESSO AS NomeAcesso FROM GLOUSUARIO WHERE IDGLOUSUARIO <> 1 ORDER BY IDGLOUSUARIO").ToListAsync();
        foreach (var u in outros)
            (await CadastroMovimento().UsuarioLiberadoAsync(u.Id)).Should()
                .Be(string.Equals(u.NomeAcesso, "SUPORTEVERSATUS", StringComparison.OrdinalIgnoreCase), $"usuário {u.Id}");
    }

    [Fact]
    public async Task Cheque_emitido_traz_o_numero_e_os_dados_do_talao()
    {
        var conta = (await _leitura.Database.SqlQuery<int>(
            $"SELECT TOP 1 IDFINCAIXABANCO AS Value FROM FINCONTABANCARIA WHERE IDGLOFILIAL = {Filial} ORDER BY IDFINCAIXABANCO").ToListAsync())
            .Should().NotBeEmpty("o banco de dev precisa de uma conta bancária").And.Subject.First();
        const int cheque = 987654, idMovto = 990001;
        var vencimento = new DateTime(2026, 12, 15);
        var hoje = new DateTime(2026, 12, 20);
        await Sql($"""
            INSERT INTO FINTALAOCHEQUE (IDFINCAIXABANCO, IDGLOFILIAL, CHEQUE, DATAINCLUSAO, HORAINCLUSAO, IDGLOUSUARIOINCLUSAO,
                PERMITEREAPRESENTAR, VENCIMENTO, NOMINAL)
            VALUES ({conta}, {Filial}, {cheque}, {hoje}, {hoje}, {Usuario}, 0, {vencimento}, {"T09A NOMINAL"})
            """);
        await Sql($"""
            INSERT INTO FINCHEQUEEMITIDOMOVTO (IDFINCHEQUEEMITIDOMOVTO, IDGLOFILIAL, IDFINCAIXABANCO, CHEQUE, IDGLOOPERACAO, IDSITUACAO,
                IDPROCESSOORIGEM, IDNATUREZA, DATAMOVTO, IDORIGEM)
            VALUES ({idMovto}, {Filial}, {conta}, {cheque}, {_operacao.IdOperacao}, 190, {(int)ProcessoOrigem.MovimentoChequeEmitido},
                {(int)NaturezaTipo.Devedora}, {hoje}, 0)
            """);

        (await CadastroMovimento().ObterChequeEmitidoAsync(idMovto)).Should()
            .Be(new ChequeEmitidoMovimentoInfo(cheque, vencimento, "T09A NOMINAL"));
        (await CadastroMovimento().ObterChequeEmitidoAsync(-1)).Should().BeNull();
    }

    private sealed record UsuarioLinha(int Id, string? NomeAcesso);
}
