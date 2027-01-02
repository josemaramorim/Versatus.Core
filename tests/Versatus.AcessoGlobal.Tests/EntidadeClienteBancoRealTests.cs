using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Moq;
using Versatus.AcessoGlobal.Domain.DTOs;
using Versatus.AcessoGlobal.Domain.Entities;
using Versatus.AcessoGlobal.Domain.Security;
using Versatus.AcessoGlobal.Domain.Services;
using Versatus.AcessoGlobal.Infrastructure;
using Versatus.AcessoGlobal.Infrastructure.Repositories;
using Versatus.Framework.Context;
using Versatus.Framework.Sequences;
using Versatus.SharedKernel.Enums;
using Xunit;

namespace Versatus.AcessoGlobal.Tests;

/// <summary>
/// spec_entidade_cliente_parte1 no banco de dev: mappings de GLOCLIENTE/GLOCLIENTEFILIAL/GLOCLIENTEEMPRESA contra o
/// INFORMATION_SCHEMA, os grupos 18, 163 e 543 do GLOTIPOENUMERADO, a leitura dos parâmetros e a inclusão do papel Cliente
/// numa entidade real com as três linhas — sempre com rollback. O CI pula (Categoria=BancoReal).
/// </summary>
[Collection(BancoRealColecao.Nome)]
[Trait("Categoria", "BancoReal")]
public class EntidadeClienteBancoRealTests
{
    private static string ConnectionString => Environment.GetEnvironmentVariable("VERSATUS_SQL_CONNECTION")
        ?? throw new InvalidOperationException("Defina a variável de ambiente VERSATUS_SQL_CONNECTION para rodar os testes de banco real.");

    private static AcessoGlobalDbContext Escrita() =>
        new(new DbContextOptionsBuilder<AcessoGlobalDbContext>().UseSqlServer(ConnectionString).Options);

    private static AcessoGlobalReadDbContext Leitura() =>
        new(new DbContextOptionsBuilder<AcessoGlobalReadDbContext>().UseSqlServer(ConnectionString).Options);

    private sealed record Coluna(string Nome, int? Tamanho, string Nulo);
    private sealed record FilialEmpresa(int IdFilial, int IdEmpresa);

    private static EntidadeClienteService Svc(AcessoGlobalDbContext context, AcessoGlobalReadDbContext read, int idFilial, int idEmpresa)
    {
        var ctx = new Mock<IContextoExecucao>();
        ctx.SetupGet(c => c.IdUsuario).Returns(1);
        ctx.SetupGet(c => c.IdEmpresa).Returns(idEmpresa);
        ctx.SetupGet(c => c.IdFilial).Returns(idFilial);
        return new EntidadeClienteService(context, new ParametroRepository(context, read), new ProjetoConsultaSqlServer(read), ctx.Object, Gerador());
    }

    /// <summary>Ids altos de teste (as cinco tabelas estão vazias no dev); o gerador real não entra na transação do teste.</summary>
    private static IGeradorSequencial Gerador()
    {
        var proximo = 990000;
        var g = new Mock<IGeradorSequencial>();
        g.Setup(s => s.ProximoAsync(It.IsAny<string>(), It.IsAny<SequencialTipo>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => ++proximo);
        return g.Object;
    }

    [Theory]
    [InlineData(typeof(Cliente), "IDGLOCLIENTE", "CONTACONTABIL")] // CL-D5: CONTACONTABIL não tem campo na tela
    [InlineData(typeof(ClienteFilial), "IDGLOCLIENTE,IDGLOFILIAL", "")]
    [InlineData(typeof(ClienteEmpresa), "IDGLOEMPRESA,IDGLOCLIENTE", "")]
    [InlineData(typeof(ClienteCartao), "IDGLOCLIENTECARTAO", "")]          // parte 2
    [InlineData(typeof(ClienteReferencia), "IDGLOCLIENTEREFERENCIA", "")]
    [InlineData(typeof(ClienteBem), "IDGLOCLIENTEBEM", "")]
    [InlineData(typeof(ClienteParente), "IDGLOCLIENTEPARENTE", "")]
    [InlineData(typeof(ClienteSocio), "IDGLOCLIENTESOCIO", "")]
    [InlineData(typeof(UsuarioFilial), "IDGLOUSUARIO,IDGLOFILIAL,IDGLOEMPRESA", "")] // parte 3 (CL3-D2)
    [InlineData(typeof(ClienteSpc), "IDGLOCLIENTESPC", "")]                           // parte 4
    [InlineData(typeof(Representante), "IDGLOREPRESENTANTE", "")]                     // spec_entidade_representante
    [InlineData(typeof(FornecedorRepresentante), "IDGLOFORNECEDOR,IDGLOREPRESENTANTE", "")]
    [InlineData(typeof(Prospecto), "IDGLOPROSPECTO", "")]                             // spec_entidade_prospecto_outro_contador
    [InlineData(typeof(EntidadeOutro), "IDGLOENTIDADEOUTRO", "")]
    [InlineData(typeof(Contador), "IDGLOCONTADOR", "")]
    [InlineData(typeof(IntermediadorComercial), "IDGLOINTERMEDIADORCOMERCIAL", "")]          // spec_entidade_intermediador_agencia
    [InlineData(typeof(IntermediadorComercialFilial), "IDGLOINTERMEDIADORCOMERCIAL,IDGLOFILIAL", "")]
    [InlineData(typeof(TipoComissao), "IDGLOTIPOCOMISSAO", "")]                         // spec_ftipocomissao
    [InlineData(typeof(TipoComissaoRegra), "IDGLOTIPOCOMISSAOREGRA", "")]
    [InlineData(typeof(Agencia), "IDGLOAGENCIA", "")]
    [InlineData(typeof(ContaBancariaAgencia), "IDFINCAIXABANCO,IDGLOFILIAL", "ACEITE,BOLETOBENEFICIARIODIFERENTE,BOLETOSACADOAVALISTA,CHEQUEPENDENTE,CODIGOCARTEIRAREMESSA,CONTATERCEIRO,CPFCNPJ,CREDITOPENDENTE,DATAALTERACAO,DATAINCLUSAO,DATAULTIMOENVIO,DEBITOPENDENTE,DIASPARAPROTESTO,DIGITOCONTA,DIRETORIOARQUIVOREMESSA,DIRETORIOARQUIVORETORNO,ENVIARSPED,ESPECIEDOCTO,GERABOLETO,GERAREMESSA,HORAALTERACAO,HORAINCLUSAO,IDENTIFICACAOEMPRESA,IDFINCONTABANCARIAVINCULADA,IDFINITEMFINANCEIROABATIMENTO,IDFINITEMFINANCEIROACRECIMOS,IDFINITEMFINANCEIRODESCONTO,IDFINITEMFINANCEIROJUROS,IDFINITEMFINANCEIROMULTA,IDGLOENTIDADEBENEFICIARIOBOLETO,IDGLOENTIDADESACADOAVALISTABOLETO,IDGLOINSTITUICAOFINANCEIRA,IDGLOUSUARIOALTERACAO,IDGLOUSUARIOINCLUSAO,IDIMPDOCUMENTOIMPRESSAO,IDTIPOARQUIVOREMESSARETORNO,IDTIPOCONTABANCARIA,LIMITE,LOCALPAGAMENTO,NUMEROCONTA,NUMEROCONVENIO,OUTRASINSTRUCOES1,OUTRASINSTRUCOES2,PERMITEEMITIRCHEQUE,POSTOCOBRANCA,PROCESSARETORNO,QUANTIDADEULTIMOENVIO,REGISTROCOBRANCA,TIPOCARTEIRA,TITULAR,ULTIMONOSSONUMERO,ULTIMONUMEROARQUIVO")] // IA-D5: só a chave e a agência
    [InlineData(typeof(Fornecedor), "IDGLOFORNECEDOR", "")]                             // spec_entidade_fornecedor_parte1
    [InlineData(typeof(FornecedorConta), "IDGLOFORNECEDORCONTA", "")]
    [InlineData(typeof(Versatus.AcessoGlobal.Domain.Finance.Banco), "IDGLOBANCO", "BOLETOPREIMPRESSO,DIASCREDITOLIQUIDACAO,DIASVENCIMENTOMINIMO,DIGITO,DIGITOCODIGOBANCOCOBRANCA,GERABOLETO,GERAREMESSA,IDIMPDOCUMENTOIMPRESSAO,IDTIPOMODULOCALCULO,IMAGEMBANCO,IMPRIMIRENDERECOAVALISTA,IMPRIMIRENDERECOBENEFICIARIO,PROCESSARETORNO,UTILIZACHECKBOLETOCOMREGISTRO,UTILIZACODIGOBANCOCOBRANCADIFERENTE,UTILIZACODIGOCARTEIRAREMESSA,UTILIZACODIGOIDENTIFICACAO,UTILIZANEGATIVACAO,UTILIZANUMEROCONVENIO,UTILIZAPOSTOCOBRANCA")] // FN-D5: só o que a busca usa (a tela é a PX-12)
    public async Task Mapping_TamanhoENulidade_BatemComOBanco(Type tipo, string pk, string naoMapeadas)
    {
        await using var context = Escrita();
        var entidade = context.Model.FindEntityType(tipo)!;
        var colunas = await context.Database.SqlQueryRaw<Coluna>(
            "SELECT COLUMN_NAME AS Nome, CHARACTER_MAXIMUM_LENGTH AS Tamanho, IS_NULLABLE AS Nulo FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = {0}",
            entidade.GetTableName()!.ToUpper()).ToListAsync();
        var banco = colunas.ToDictionary(c => c.Nome.ToUpper());

        var erros = new List<string>();
        foreach (var p in entidade.GetProperties())
        {
            var nome = p.GetColumnName().ToUpper();
            if (!banco.TryGetValue(nome, out var c)) { erros.Add($"{nome}: não existe"); continue; }
            if (p.GetMaxLength() is { } t && t != c.Tamanho) erros.Add($"{nome}: {t} x {c.Tamanho}");
            if (p.IsNullable != (c.Nulo == "YES")) erros.Add($"{nome}: nulidade");
        }
        Assert.Empty(erros);
        var faltam = banco.Keys.Except(entidade.GetProperties().Select(p => p.GetColumnName().ToUpper())).OrderBy(x => x);
        Assert.Equal(naoMapeadas, string.Join(",", faltam));
        Assert.Equal(pk, string.Join(",", entidade.FindPrimaryKey()!.Properties.Select(p => p.GetColumnName().ToUpper())));
    }

    [Theory]
    [InlineData(EntidadeClienteService.GrupoTipoFrete, "19,20,767,768,1445,1446")]
    [InlineData(EntidadeClienteService.GrupoDiaSemana, "164,165,166,167,168,169,170")]
    [InlineData(EntidadeClienteService.GrupoImovel, "544,545,546")]
    [InlineData(ClienteListasRegras.GrupoTipoCartao, "563,564")]                // parte 2 (Regra 19)
    [InlineData(ClienteListasRegras.GrupoTipoReferencia, "553,554,555,556")]
    [InlineData(ClienteListasRegras.GrupoSituacaoBem, "548,549,550,551")]
    [InlineData(ClienteListasRegras.GrupoTipoParente, "558,559,560,561")]
    [InlineData(ClienteListasRegras.GrupoGrauParente, "573,574,575,576,577")]
    [InlineData(ClienteSpcService.GrupoTipoSpc, "566,567,568")]                  // parte 4 (Regra 19)
    [InlineData(ClienteSpcService.GrupoMeioSpc, "570,571")]
    [InlineData(ClienteSpcService.GrupoSituacaoSpc, "892,893,894")]
    public async Task Enumerados_DoBanco_SaoOsDoLegado(int grupo, string codigos)
    {
        await using var read = Leitura();
        var filhos = await read.TiposEnumerados.AsNoTracking().Where(t => t.IdTipoEnumeradoPai == grupo)
            .OrderBy(t => t.IdTipoEnumerado).Select(t => t.IdTipoEnumerado).ToListAsync();
        Assert.Equal(codigos, string.Join(",", filhos));
        Assert.True(await read.TiposEnumerados.AnyAsync(t => t.IdTipoEnumerado == EntidadeClienteService.NaoInformado)); // "Não informado"
    }

    [Fact]
    public async Task Parametros_SaoLidosSemErro_ComONivelPerfilSemValor()
    {
        await using var context = Escrita();
        await using var read = Leitura();
        var fe = await read.Database.SqlQueryRaw<FilialEmpresa>(
            "SELECT TOP 1 IDGLOFILIAL AS IdFilial, IDGLOEMPRESA AS IdEmpresa FROM GLOFILIAL ORDER BY IDGLOFILIAL").SingleAsync();

        var d = await Svc(context, read, fe.IdFilial, fe.IdEmpresa).ObterAsync(0);

        Assert.False(d.Existe);
        Assert.False(d.ConceitoTravado);       // PAR-04: nível Perfil ainda não é lido (RV-13)
        Assert.Null(d.IdClienteConceito);      // PAR-10: idem
    }

    [Fact]
    public async Task Projeto_ConsultaOBanco()
    {
        await using var read = Leitura();
        var fe = await read.Database.SqlQueryRaw<FilialEmpresa>(
            "SELECT TOP 1 IDGLOFILIAL AS IdFilial, IDGLOEMPRESA AS IdEmpresa FROM GLOFILIAL ORDER BY IDGLOFILIAL").SingleAsync();
        var consulta = new ProjetoConsultaSqlServer(read);

        Assert.Null(await consulta.TipoAsync(-1, fe.IdFilial));
        Assert.NotNull(await consulta.LookupAsync(fe.IdFilial, null));
    }

    [Fact]
    public async Task EntidadeReal_IncluiOPapelCliente_ComAsTresLinhas_ComRollback()
    {
        await using var context = Escrita();
        await using var read = Leitura();
        var fe = await read.Database.SqlQueryRaw<FilialEmpresa>(
            "SELECT TOP 1 IDGLOFILIAL AS IdFilial, IDGLOEMPRESA AS IdEmpresa FROM GLOFILIAL ORDER BY IDGLOFILIAL").SingleAsync();
        var idEntidade = await read.Database.SqlQueryRaw<int>(
            "SELECT TOP 1 e.IDGLOENTIDADE AS Value FROM GLOENTIDADE e WHERE NOT EXISTS (SELECT 1 FROM GLOCLIENTE c WHERE c.IDGLOCLIENTE = e.IDGLOENTIDADE) ORDER BY e.IDGLOENTIDADE")
            .SingleAsync();
        var rota = await read.Rotas.AsNoTracking().Where(r => r.IdFilial == fe.IdFilial).Select(r => (int?)r.IdRota).FirstOrDefaultAsync();
        var svc = Svc(context, read, fe.IdFilial, fe.IdEmpresa);

        await using var transacao = await context.Database.BeginTransactionAsync();
        var erros = await svc.SincronizarAsync(idEntidade, true,
            new SalvarClienteDto { Profissao = "Teste", IdRotaVenda = rota, IdImovel = 545, IdDiaSemanaCobranca = 164 });
        context.ChangeTracker.Clear();
        var cliente = await context.Clientes.AsNoTracking().SingleOrDefaultAsync(c => c.IdCliente == idEntidade);
        var filial = await context.ClientesFilial.AsNoTracking().SingleOrDefaultAsync(f => f.IdCliente == idEntidade && f.IdFilial == fe.IdFilial);
        var empresa = await context.ClientesEmpresa.AsNoTracking().SingleOrDefaultAsync(e => e.IdCliente == idEntidade && e.IdEmpresa == fe.IdEmpresa);
        var lido = await svc.ObterAsync(idEntidade);
        await transacao.RollbackAsync();

        Assert.Empty(erros);
        Assert.NotNull(cliente);
        Assert.Equal("Teste", cliente!.Profissao);
        Assert.Equal(545, cliente.IdImovel);
        Assert.NotNull(filial);
        Assert.Equal(idEntidade, filial!.IdOrigem);
        Assert.Equal((int)ProcessoOrigem.ClienteFilial, filial.IdProcessoOrigem);
        Assert.Equal(rota, filial.IdRotaEntrega); // CL-06
        Assert.NotNull(empresa);
        Assert.True(lido.Existe);
        Assert.Equal(164, lido.IdDiaSemanaCobranca);
        Assert.False(await read.Clientes.AnyAsync(c => c.IdCliente == idEntidade)); // rollback
    }

    [Fact]
    public void Enums_DoSistemaNovo_SaoOsCodigosDoBanco()
    {
        Assert.Equal("563,564", string.Join(",", Enum.GetValues<TipoCartao>().Select(e => (int)e)));
        Assert.Equal("553,554,555,556", string.Join(",", Enum.GetValues<TipoReferencia>().Select(e => (int)e)));
        Assert.Equal("548,549,550,551", string.Join(",", Enum.GetValues<SituacaoClienteBem>().Select(e => (int)e)));
        Assert.Equal("558,559,560,561", string.Join(",", Enum.GetValues<TipoParente>().Select(e => (int)e)));
        Assert.Equal("573,574,575,576,577", string.Join(",", Enum.GetValues<GrauParente>().Select(e => (int)e)));
    }

    [Fact]
    public async Task EntidadeReal_AsCincoListas_IncluiAlteraExcluiETiraOPapel_ComRollback()
    {
        await using var context = Escrita();
        await using var read = Leitura();
        var fe = await read.Database.SqlQueryRaw<FilialEmpresa>(
            "SELECT TOP 1 IDGLOFILIAL AS IdFilial, IDGLOEMPRESA AS IdEmpresa FROM GLOFILIAL ORDER BY IDGLOFILIAL").SingleAsync();
        var idEntidade = await read.Database.SqlQueryRaw<int>(
            "SELECT TOP 1 e.IDGLOENTIDADE AS Value FROM GLOENTIDADE e WHERE NOT EXISTS (SELECT 1 FROM GLOCLIENTE c WHERE c.IDGLOCLIENTE = e.IDGLOENTIDADE) ORDER BY e.IDGLOENTIDADE")
            .SingleAsync();
        var idTipoBem = await read.TiposBem.AsNoTracking().Select(t => t.IdTipoBem).FirstAsync();
        var svc = Svc(context, read, fe.IdFilial, fe.IdEmpresa);

        await using var transacao = await context.Database.BeginTransactionAsync();
        var erros1 = await svc.SincronizarAsync(idEntidade, true, new SalvarClienteDto
        {
            Cartoes = [new() { TipoCartao = 563, Nome = "Visa" }, new() { TipoCartao = 564, Nome = "Master" }],
            Referencias = [new() { TipoReferencia = 553, Nome = "Loja", Telefone = "6533334444", DataCadastro = DateTime.Today, Observacao = "obs" }],
            Bens = [new() { IdTipoBem = idTipoBem, Descricao = "Casa", Valor = 1234.5m, SituacaoBem = 548 }],
            Parentes = [new() { TipoParente = 558, GrauParente = 573, Nome = "Filho", DataNascimento = new DateTime(2010, 1, 1), Renda = 10m }],
            Socios = [new() { Nome = "Sócio", Cpf = "52998224725", Participacao = 12.5m, Assina = true }],
        });
        context.ChangeTracker.Clear();
        var lido1 = await svc.ObterAsync(idEntidade);

        var cartoes = lido1.Cartoes!;
        var erros2 = await svc.SincronizarAsync(idEntidade, true, new SalvarClienteDto
        {
            Cartoes = [cartoes[0] with { Nome = "Visa Ouro" }],  // altera um, exclui o outro
            Socios = [],                                          // exclui
        });
        context.ChangeTracker.Clear();
        var lido2 = await svc.ObterAsync(idEntidade);

        var erros3 = await svc.SincronizarAsync(idEntidade, false, null); // OP-CL2-03
        context.ChangeTracker.Clear();
        var restam = await context.ClientesCartao.CountAsync(c => c.IdCliente == idEntidade)
                     + await context.ClientesBem.CountAsync(c => c.IdCliente == idEntidade)
                     + await context.ClientesReferencia.CountAsync(c => c.IdCliente == idEntidade)
                     + await context.ClientesParente.CountAsync(c => c.IdCliente == idEntidade);
        var clienteFica = await context.Clientes.AnyAsync(c => c.IdCliente == idEntidade);
        await transacao.RollbackAsync();

        Assert.Empty(erros1);
        Assert.Equal(2, lido1.Cartoes!.Count);
        Assert.Equal("obs", lido1.Referencias!.Single().Observacao);
        Assert.Equal(1234.5m, lido1.Bens!.Single().Valor);
        Assert.Equal(573, lido1.Parentes!.Single().GrauParente);
        Assert.True(lido1.Socios!.Single().Assina);
        Assert.Equal(12.5m, lido1.Socios!.Single().Participacao);

        Assert.Empty(erros2);
        Assert.Equal("Visa Ouro", lido2.Cartoes!.Single().Nome);
        Assert.Equal(cartoes[0].IdClienteCartao, lido2.Cartoes!.Single().IdClienteCartao);
        Assert.Empty(lido2.Socios!);
        Assert.Single(lido2.Bens!); // lista nula: não mexe

        Assert.Empty(erros3);
        Assert.Equal(0, restam);
        Assert.False(clienteFica);
        Assert.False(await read.Clientes.AnyAsync(c => c.IdCliente == idEntidade)); // rollback
    }
    // ── Parte 3: aba Filial (spec_entidade_cliente_parte3) ──

    /// <summary>Parte 4: Registro e Baixa num cliente real — situação, conceito, histórico e a trava do RV-61.</summary>
    [Fact]
    public async Task EntidadeReal_Spc_RegistroEBaixa_MudamASituacao_ETravamAExclusao_ComRollback()
    {
        await using var context = Escrita();
        await using var read = Leitura();
        var fe = await read.Database.SqlQueryRaw<FilialEmpresa>(
            "SELECT TOP 1 IDGLOFILIAL AS IdFilial, IDGLOEMPRESA AS IdEmpresa FROM GLOFILIAL ORDER BY IDGLOFILIAL").SingleAsync();
        var idCliente = await read.Database.SqlQueryRaw<int>("SELECT TOP 1 IDGLOCLIENTE AS Value FROM GLOCLIENTE ORDER BY IDGLOCLIENTE").SingleAsync();
        const int idConceito = 990999; // o dev não tem conceito: criado na transação do teste
        var ctx = new Mock<IContextoExecucao>();
        ctx.SetupGet(c => c.IdUsuario).Returns(1);
        ctx.SetupGet(c => c.IdEmpresa).Returns(fe.IdEmpresa);
        ctx.SetupGet(c => c.IdFilial).Returns(fe.IdFilial);
        var spc = new ClienteSpcService(context, new ParametroRepository(context, read), ctx.Object, Gerador());
        var antes = await read.Clientes.AsNoTracking().SingleAsync(c => c.IdCliente == idCliente);

        await using var transacao = await context.Database.BeginTransactionAsync();
        context.ClientesConceito.Add(new Versatus.AcessoGlobal.Domain.Commercial.ClienteConceito { IdClienteConceito = idConceito, Descricao = "Teste SPC" });
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();
        var r1 = await spc.IncluirAsync(new SalvarClienteSpcDto { IdCliente = idCliente, TipoSpc = 566, Observacao = "teste" });
        context.ChangeTracker.Clear();
        var negativado = (await context.Clientes.AsNoTracking().SingleAsync(c => c.IdCliente == idCliente)).SituacaoSPC;
        var sugestao = await spc.SugerirAsync(idCliente, 568);
        var r2 = await spc.IncluirAsync(new SalvarClienteSpcDto { IdCliente = idCliente, TipoSpc = 568, IdConceito = idConceito });
        context.ChangeTracker.Clear();
        var depois = await context.Clientes.AsNoTracking().SingleAsync(c => c.IdCliente == idCliente);
        var dados = await spc.ObterAsync(idCliente);
        var motivo = await ClienteSpcService.MotivoNaoExcluirAsync(context, idCliente);
        await transacao.RollbackAsync();

        Assert.True(r1.IsSuccess, string.Join("; ", r1.Errors.Select(e => e.Mensagem)));
        Assert.True(r2.IsSuccess, string.Join("; ", r2.Errors.Select(e => e.Mensagem)));
        Assert.Equal(SituacaoClienteSPC.Negativado, negativado);
        Assert.Equal(antes.IdClienteConceito, sugestao!.IdConceito); // ConceitoBaixadoClienteSPC sem valor no dev
        Assert.Equal(SituacaoClienteSPC.Normal, depois.SituacaoSPC);
        Assert.Equal(idConceito, depois.IdClienteConceito);
        Assert.Equal([568, 566], dados!.Historico.Select(h => h.TipoSpc).Take(2));
        Assert.StartsWith("1 - ", dados.Historico[0].Usuario);
        Assert.Equal(ClienteSpcService.MsgExclusaoComSpc, motivo);
        Assert.False(await read.ClientesSpc.AnyAsync(s => s.IdCliente == idCliente)); // rollback
    }

    [Fact]
    public async Task Lookup_DeClientes_TrazONomeDaEntidade()
    {
        await using var context = Escrita();
        await using var read = Leitura();
        var lista = await Svc(context, read, 1, 1).LookupAsync("a");
        Assert.NotEmpty(lista);
        Assert.True(lista.Count <= 50);
        var id = int.Parse(lista[0].Id);
        Assert.True(await read.Clientes.AnyAsync(c => c.IdCliente == id));
    }

    [Fact]
    public async Task Lookup_DeFiliais_SaoAsAtivasDaVwFilial()
    {
        await using var context = Escrita();
        var lista = await new OrganizacaoService(context).ListarFiliaisLookupAsync();
        var vw = await context.Database.SqlQueryRaw<int>("SELECT IDGLOFILIAL AS Value FROM VWFILIAL WHERE ATIVO = 1").ToListAsync();
        Assert.Equal(vw.OrderBy(x => x), lista.Select(f => f.IdFilial));
        Assert.All(lista, f => Assert.False(string.IsNullOrWhiteSpace(f.Nome)));
    }

    [Fact]
    public async Task EntidadeReal_AbaFilial_DesligaELigaOAtivo_ERecusaFilialInexistente_ComRollback()
    {
        await using var context = Escrita();
        await using var read = Leitura();
        var fe = await read.Database.SqlQueryRaw<FilialEmpresa>(
            "SELECT TOP 1 IDGLOFILIAL AS IdFilial, IDGLOEMPRESA AS IdEmpresa FROM GLOFILIAL ORDER BY IDGLOFILIAL").SingleAsync();
        var idCliente = await read.Database.SqlQueryRaw<int>(
            "SELECT TOP 1 IDGLOCLIENTE AS Value FROM GLOCLIENTEFILIAL WHERE IDGLOFILIAL = {0} AND ATIVO = 1 ORDER BY IDGLOCLIENTE", fe.IdFilial)
            .SingleAsync();
        var svc = Svc(context, read, fe.IdFilial, fe.IdEmpresa);
        var lido = await svc.ObterAsync(idCliente);

        await using var transacao = await context.Database.BeginTransactionAsync();
        var erros1 = await svc.SincronizarAsync(idCliente, true,
            lido with { Filiais = [new() { IdFilial = fe.IdFilial, Ativo = false }] });
        context.ChangeTracker.Clear();
        var desligada = await context.ClientesFilial.AsNoTracking().SingleAsync(f => f.IdCliente == idCliente && f.IdFilial == fe.IdFilial);

        var erros2 = await svc.SincronizarAsync(idCliente, true,
            lido with { Filiais = [new() { IdFilial = fe.IdFilial, Ativo = true }, new() { IdFilial = 999999, Ativo = true }] });
        context.ChangeTracker.Clear();
        await transacao.RollbackAsync();

        Assert.Single(lido.Filiais!, f => f.IdFilial == fe.IdFilial && f.Logada && f.Gravada && !string.IsNullOrEmpty(f.NomeFilial));
        Assert.Contains(fe.IdFilial, lido.FiliaisUsuario);
        Assert.Empty(erros1);
        Assert.False(desligada.Ativo);
        Assert.Equal([ClienteListasRegras.MsgFilialNaoCadastrada], erros2.Select(e => e.Mensagem));
        Assert.True(await read.ClientesFilial.AnyAsync(f => f.IdCliente == idCliente && f.IdFilial == fe.IdFilial && f.Ativo)); // rollback
    }

    /// <summary>spec_entidade_representante OP-RP-01/03: marcar o papel numa entidade real cria a linha; desmarcar exclui.</summary>
    [Fact]
    public async Task EntidadeReal_Representante_MarcarCria_DesmarcarExclui_ComRollback()
    {
        await using var context = Escrita();
        await using var read = Leitura();
        var idEntidade = await read.Database.SqlQueryRaw<int>(
            "SELECT TOP 1 e.IDGLOENTIDADE AS Value FROM GLOENTIDADE e WHERE NOT EXISTS (SELECT 1 FROM GLOREPRESENTANTE r WHERE r.IDGLOREPRESENTANTE = e.IDGLOENTIDADE) ORDER BY e.IDGLOENTIDADE").SingleAsync();
        var ctx = new Mock<IContextoExecucao>();
        ctx.SetupGet(c => c.IdUsuario).Returns(1);
        var svc = new EntidadeRepresentanteService(context, ctx.Object);

        await using var transacao = await context.Database.BeginTransactionAsync();
        var e1 = await svc.SincronizarAsync(idEntidade, true, new SalvarRepresentanteDto { Ativo = true });
        context.ChangeTracker.Clear();
        var dados = await svc.ObterAsync(idEntidade);
        var lookup = await svc.LookupAsync(idEntidade.ToString());
        var e2 = await svc.SincronizarAsync(idEntidade, false, null);
        context.ChangeTracker.Clear();
        var depois = await context.Representantes.AsNoTracking().AnyAsync(r => r.IdRepresentante == idEntidade);
        await transacao.RollbackAsync();

        Assert.Empty(e1);
        Assert.Empty(e2);
        Assert.True(dados.Existe);
        Assert.StartsWith("1 - ", dados.UsuarioInclusao);
        Assert.Contains(lookup, l => l.Id == idEntidade.ToString());
        Assert.False(depois);
        Assert.False(await read.Representantes.AnyAsync(r => r.IdRepresentante == idEntidade)); // rollback
    }
    /// <summary>
    /// spec_entidade_prospecto_outro_contador OP-PO-01/03, OP-CT-03/04, PC-D6: numa entidade real, marcar os três papéis
    /// cria as linhas; desmarcar exclui; a trava do contador lê a GLOFILIAL.IDGLOCONTADOR.
    /// </summary>
    [Fact]
    public async Task EntidadeReal_ProspectoOutroContador_MarcarCria_DesmarcarExclui_ComRollback()
    {
        await using var context = Escrita();
        await using var read = Leitura();
        var idEntidade = await read.Database.SqlQueryRaw<int>(
            "SELECT TOP 1 e.IDGLOENTIDADE AS Value FROM GLOENTIDADE e WHERE NOT EXISTS (SELECT 1 FROM GLOCONTADOR c WHERE c.IDGLOCONTADOR = e.IDGLOENTIDADE) " +
            "AND NOT EXISTS (SELECT 1 FROM GLOFILIAL f WHERE f.IDGLOCONTADOR = e.IDGLOENTIDADE) ORDER BY e.IDGLOENTIDADE").SingleAsync();
        var ctx = new Mock<IContextoExecucao>();
        ctx.SetupGet(c => c.IdUsuario).Returns(1);
        var svc = new EntidadePapeisSimplesService(context, ctx.Object, new ParametroRepository(context, read));

        await using var transacao = await context.Database.BeginTransactionAsync();
        var e1 = await svc.SincronizarProspectoAsync(idEntidade, true, null);
        var e2 = await svc.SincronizarOutroAsync(idEntidade, true, null);
        var e3 = await svc.SincronizarContadorAsync(idEntidade, true, new SalvarContadorDto { Crc = "CRC-TESTE" });
        context.ChangeTracker.Clear();
        var contador = await svc.ObterContadorAsync(idEntidade);
        var prospecto = await svc.ObterProspectoAsync(idEntidade);
        var motivo = await svc.MotivoNaoExcluirAsync(idEntidade);
        var e4 = await svc.SincronizarProspectoAsync(idEntidade, false, null);
        var e5 = await svc.SincronizarOutroAsync(idEntidade, false, null);
        var e6 = await svc.SincronizarContadorAsync(idEntidade, false, null);
        context.ChangeTracker.Clear();
        var sobrou = await context.Prospectos.AnyAsync(p => p.Id == idEntidade) || await context.EntidadesOutro.AnyAsync(p => p.Id == idEntidade)
            || await context.Contadores.AnyAsync(p => p.Id == idEntidade);
        await transacao.RollbackAsync();

        Assert.Empty(e1.Concat(e2).Concat(e3).Concat(e4).Concat(e5).Concat(e6));
        Assert.True(contador.Existe);
        Assert.Equal("CRC-TESTE", contador.Crc);
        Assert.True(prospecto.Existe);
        Assert.StartsWith("1 - ", prospecto.UsuarioInclusao);
        Assert.Null(motivo);
        Assert.False(sobrou);
        Assert.False(await read.Contadores.AnyAsync(c => c.Id == idEntidade)); // rollback
    }

    /// <summary>
    /// spec_entidade_intermediador_agencia OP-IC-01..03, OP-AG-01/03, IA-D5: numa entidade real, marcar os dois papéis
    /// cria as linhas (a do intermediador na filial logada); desmarcar exclui; a agência do dev em conta bancária é lida.
    /// </summary>
    [Fact]
    public async Task EntidadeReal_IntermediadorEAgencia_MarcarCria_DesmarcarExclui_ComRollback()
    {
        await using var context = Escrita();
        await using var read = Leitura();
        var idEntidade = await read.Database.SqlQueryRaw<int>(
            "SELECT TOP 1 e.IDGLOENTIDADE AS Value FROM GLOENTIDADE e WHERE e.ATIVO = 1 AND NOT EXISTS (SELECT 1 FROM GLOAGENCIA a WHERE a.IDGLOAGENCIA = e.IDGLOENTIDADE) " +
            "AND NOT EXISTS (SELECT 1 FROM GLOINTERMEDIADORCOMERCIAL i WHERE i.IDGLOINTERMEDIADORCOMERCIAL = e.IDGLOENTIDADE) ORDER BY e.IDGLOENTIDADE").SingleAsync();
        var idFilial = await read.Database.SqlQueryRaw<int>("SELECT TOP 1 IDGLOFILIAL AS Value FROM GLOFILIAL ORDER BY IDGLOFILIAL").SingleAsync();
        var idBanco = await read.Database.SqlQueryRaw<int>("SELECT TOP 1 IDGLOBANCO AS Value FROM GLOBANCO ORDER BY IDGLOBANCO").SingleAsync();
        var ctx = new Mock<IContextoExecucao>();
        ctx.SetupGet(c => c.IdUsuario).Returns(1);
        ctx.SetupGet(c => c.IdFilial).Returns(idFilial);
        var svc = new EntidadePapeisSimplesService(context, ctx.Object, new ParametroRepository(context, read));

        await using var transacao = await context.Database.BeginTransactionAsync();
        var e1 = await svc.SincronizarIntermediadorAsync(idEntidade, true,
            new SalvarIntermediadorDto { AtivoFilial = true, IdentificacaoIntermediador = "TESTE" });
        var e2 = await svc.SincronizarAgenciaAsync(idEntidade, true,
            new SalvarAgenciaDto { IdBanco = idBanco, Numero = "9999", Descricao = "Agência teste" });
        context.ChangeTracker.Clear();
        var inter = await svc.ObterIntermediadorAsync(idEntidade);
        var agencia = await svc.ObterAgenciaAsync(idEntidade);
        var aviso = await svc.AvisoAgenciaAsync(idEntidade);
        var e3 = await svc.SincronizarIntermediadorAsync(idEntidade, false, null);
        var e4 = await svc.SincronizarAgenciaAsync(idEntidade, false, null);
        context.ChangeTracker.Clear();
        var sobrou = await context.Intermediadores.AnyAsync(p => p.Id == idEntidade) || await context.Agencias.AnyAsync(p => p.Id == idEntidade)
            || await context.IntermediadoresFilial.AnyAsync(f => f.IdIntermediadorComercial == idEntidade);
        var contaUsaAgencia = await context.ContasBancariasAgencia.AsNoTracking().Select(c => c.IdAgencia).ToListAsync();
        await transacao.RollbackAsync();

        Assert.Empty(e1.Concat(e2).Concat(e3).Concat(e4));
        Assert.True(inter.AtivoFilial);
        Assert.Equal("TESTE", inter.IdentificacaoIntermediador);
        Assert.Equal("9999", agencia.Numero);
        Assert.False(string.IsNullOrEmpty(agencia.DescricaoBanco));
        Assert.Equal(EntidadePapeisSimplesService.AvisoDigitoAgencia, aviso);
        Assert.False(sobrou);
        foreach (var id in contaUsaAgencia.Distinct())
            Assert.Equal(EntidadePapeisSimplesService.MsgAgenciaVinculadaConta, await svc.MotivoNaoExcluirAgenciaAsync(id));
        Assert.False(await read.Agencias.AnyAsync(a => a.Id == idEntidade)); // rollback
    }

    [Fact]
    public async Task EntidadeReal_Fornecedor_ContaERepresentante_MarcarCria_DesmarcarExclui_ComRollback()
    {
        await using var context = Escrita();
        await using var read = Leitura();
        var idEntidade = await read.Database.SqlQueryRaw<int>(
            "SELECT TOP 1 e.IDGLOENTIDADE AS Value FROM GLOENTIDADE e WHERE NOT EXISTS (SELECT 1 FROM GLOFORNECEDOR f WHERE f.IDGLOFORNECEDOR = e.IDGLOENTIDADE) AND NOT EXISTS (SELECT 1 FROM GLOREPRESENTANTE r WHERE r.IDGLOREPRESENTANTE = e.IDGLOENTIDADE) ORDER BY e.IDGLOENTIDADE").SingleAsync();
        var idRepr = await read.Database.SqlQueryRaw<int>(
            "SELECT TOP 1 e.IDGLOENTIDADE AS Value FROM GLOENTIDADE e WHERE e.IDGLOENTIDADE <> {0} AND NOT EXISTS (SELECT 1 FROM GLOREPRESENTANTE r WHERE r.IDGLOREPRESENTANTE = e.IDGLOENTIDADE) ORDER BY e.IDGLOENTIDADE DESC", idEntidade).SingleAsync();
        var idBanco = await read.Bancos.AsNoTracking().Where(b => b.Ativo).OrderBy(b => b.IdBanco).Select(b => b.IdBanco).FirstAsync();
        var ctx = new Mock<IContextoExecucao>();
        ctx.SetupGet(c => c.IdUsuario).Returns(1);
        var svc = new EntidadeFornecedorService(context, ctx.Object, Gerador());
        var dto = new SalvarFornecedorDto
        {
            CodigoAlternativo = "TESTE",
            Representantes = new() { idRepr },
            Contas = new()
            {
                new SalvarFornecedorContaDto
                {
                    IdBanco = idBanco, Agencia = "1234", DigitoAgencia = "5", ContaCorrente = "1234567890", DigitoConta = "12",
                    TipoConta = "Corrente", Favorecido = new string('F', 60), CpfCnpjFavorecido = "12345678000199", Complemento = "teste",
                },
            },
        };

        await using var transacao = await context.Database.BeginTransactionAsync();
        var er = await new EntidadeRepresentanteService(context, ctx.Object).SincronizarAsync(idRepr, true, null);
        var e1 = await svc.SincronizarAsync(idEntidade, true, dto);
        context.ChangeTracker.Clear();
        var dados = await svc.ObterAsync(idEntidade);
        var e2 = await svc.SincronizarAsync(idEntidade, false, null);
        context.ChangeTracker.Clear();
        var depois = await context.Fornecedores.AsNoTracking().AnyAsync(f => f.IdFornecedor == idEntidade);
        var contas = await context.FornecedoresConta.AsNoTracking().CountAsync(c => c.IdFornecedor == idEntidade);
        await transacao.RollbackAsync();

        Assert.Empty(er);
        Assert.Empty(e1);
        Assert.Empty(e2);
        Assert.True(dados.Existe);
        Assert.True(dados.FornecedorCotacao); // OP-FN-01
        Assert.Equal("TESTE", dados.CodigoAlternativo);
        Assert.Contains(dados.Representantes, r => r.IdRepresentante == idRepr);
        var conta = Assert.Single(dados.Contas);
        Assert.Equal(50, conta.Favorecido!.Length); // VAL-FN-05
        Assert.False(string.IsNullOrEmpty(conta.DescricaoBanco));
        Assert.False(depois);
        Assert.Equal(0, contas);
        Assert.False(await read.Fornecedores.AnyAsync(f => f.IdFornecedor == idEntidade)); // rollback
    }

    [Fact]
    public async Task BancoReal_LookupBancos_BateComAGloBanco()
    {
        await using var context = Escrita();
        await using var read = Leitura();
        var svc = new EntidadeFornecedorService(context, new Mock<IContextoExecucao>().Object, Gerador());
        var todos = await svc.LookupBancosAsync(null);
        var ativos = await read.Database.SqlQueryRaw<int>("SELECT COUNT(*) AS Value FROM GLOBANCO WHERE ATIVO = 1").SingleAsync();
        Assert.Equal(Math.Min(50, ativos), todos.Count);
        var inativo = await read.Database.SqlQueryRaw<int>("SELECT TOP 1 IDGLOBANCO AS Value FROM GLOBANCO WHERE ATIVO = 0").SingleAsync();
        Assert.Contains(await svc.LookupBancosAsync(inativo.ToString()), b => b.Id == inativo.ToString());
    }
}
