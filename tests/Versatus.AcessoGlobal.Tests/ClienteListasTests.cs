using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Moq;
using Versatus.AcessoGlobal.Domain.Commercial;
using Versatus.AcessoGlobal.Domain.DTOs;
using Versatus.AcessoGlobal.Domain.Entities;
using Versatus.AcessoGlobal.Domain.Organization;
using Versatus.AcessoGlobal.Domain.Repositories;
using Versatus.AcessoGlobal.Domain.Services;
using Versatus.AcessoGlobal.Infrastructure;
using Versatus.Framework.Context;
using Versatus.Framework.Sequences;
using Versatus.SharedKernel.Enums;
using Xunit;
using static Versatus.AcessoGlobal.Domain.Services.ClienteListasRegras;

namespace Versatus.AcessoGlobal.Tests;

/// <summary>
/// spec docs/spec_entidade_cliente_parte2.md v1.0 — as cinco listas do cliente: VAL-CC/CR/CB/CP/CS, OP-CL2-01..05,
/// CL2-D3/D4 e o PAR-03 no CPF do sócio (Regra 21).
/// </summary>
public class ClienteListasTests : IDisposable
{
    private const int Empresa = 1;
    private const int Filial = 1;
    private const int Id = 500;
    private static readonly DateTime Hoje = new(2026, 12, 31);

    private readonly SqliteConnection _connection;
    private readonly AcessoGlobalDbContext _context;
    private readonly Mock<IParametroRepository> _par = new();
    private readonly Mock<IContextoExecucao> _ctx = new();
    private readonly Mock<IGeradorSequencial> _gerador = new();
    private int _proximo = 900;
    private readonly List<string> _sequenciais = [];

    public ClienteListasTests()
    {
        _connection = new SqliteConnection("Filename=:memory:;Foreign Keys=True");
        _connection.Open();
        _context = new AcessoGlobalDbContext(new DbContextOptionsBuilder<AcessoGlobalDbContext>().UseSqlite(_connection).Options);
        _context.Database.EnsureCreated();
        _context.Grupos.Add(new Grupo { IdGrupo = 1, Nome = "G" });
        _context.Empresas.Add(new Empresa { IdEmpresa = Empresa, IdGrupo = 1, Nome = "E1" });
        _context.Filiais.Add(new Filial { IdFilial = Filial, IdEmpresa = Empresa, Nome = "F1" });
        _context.Entidades.Add(new Entidade { IdEntidade = Id, Nome = "Cliente", IsCliente = true });
        _context.TiposBem.Add(new TipoBem { IdTipoBem = 3, Descricao = "Imóvel" });
        _context.SaveChanges();
        _context.ChangeTracker.Clear();

        _ctx.SetupGet(c => c.IdUsuario).Returns(7);
        _ctx.SetupGet(c => c.IdEmpresa).Returns(Empresa);
        _ctx.SetupGet(c => c.IdFilial).Returns(Filial);
        _gerador.Setup(g => g.ProximoAsync(It.IsAny<string>(), It.IsAny<SequencialTipo>(), It.IsAny<CancellationToken>()))
            .Callback<string, SequencialTipo, CancellationToken>((n, t, _) => { t.Should().Be(SequencialTipo.Geral); _sequenciais.Add(n); })
            .ReturnsAsync(() => ++_proximo);
    }

    public void Dispose()
    {
        _context.Dispose();
        _connection.Dispose();
    }

    private EntidadeClienteService Svc() =>
        new(_context, _par.Object, new Mock<IProjetoConsulta>().Object, _ctx.Object, _gerador.Object);

    private void Par03(string? valor) =>
        _par.Setup(p => p.GetParametroValorAsync(EntidadeTelefoneContatoService.ParAceitaCnpjCpfInvalido, Empresa, Filial,
            It.IsAny<CancellationToken>())).ReturnsAsync(valor);

    private async Task<List<Versatus.Framework.Validation.ValidationError>> Gravar(SalvarClienteDto dto)
    {
        var erros = await Svc().SincronizarAsync(Id, true, dto);
        _context.ChangeTracker.Clear();
        return erros;
    }

    private static SalvarClienteDto Completo() => new()
    {
        Cartoes = [new() { TipoCartao = 563, Nome = "Visa" }],
        Referencias = [new() { TipoReferencia = 553, Nome = "Loja A", Telefone = "6533334444", DataCadastro = Hoje.AddDays(-10) }],
        Bens = [new() { IdTipoBem = 3, Descricao = "Casa", Valor = 150000m, SituacaoBem = 548 }],
        Parentes = [new() { TipoParente = 558, GrauParente = 573, Nome = "Filho", DataNascimento = new DateTime(2010, 1, 1) }],
        Socios = [new() { Nome = "Sócio A", Cpf = "529.982.247-25", Participacao = 50m }],
    };

    // ── Cartão ──

    [Fact]
    public void VALCC01_MesmoTipoEMesmoNome_SemDiferenciarMaiusculas_Recusa()
    {
        var lista = new[] { new ClienteCartao { TipoCartao = TipoCartao.Debito, Nome = "Visa" },
                            new ClienteCartao { TipoCartao = TipoCartao.Debito, Nome = "VISA" } };
        ValidarCartoes(lista).Select(e => e.Mensagem).Should().Equal(MsgCartaoRepetido);
    }

    [Fact]
    public void VALCC01_MesmoNomeComOutroTipo_Aceita()
    {
        var lista = new[] { new ClienteCartao { TipoCartao = TipoCartao.Debito, Nome = "Visa" },
                            new ClienteCartao { TipoCartao = TipoCartao.Credito, Nome = "Visa" } };
        ValidarCartoes(lista).Should().BeEmpty();
    }

    [Fact]
    public void VALCC02_TipoENomeObrigatorios()
    {
        var c = ParaEntidade(Id, new SalvarClienteCartaoDto { TipoCartao = null, Nome = "  " });
        ValidarCartoes([c]).Select(e => e.Mensagem).Should().BeEquivalentTo([MsgTipoCartao, MsgNomeCartao]);
    }

    [Fact]
    public void Regra19_CodigoForaDoGrupo_CaiNoObrigatorio()
    {
        var c = ParaEntidade(Id, new SalvarClienteCartaoDto { TipoCartao = 553, Nome = "X" }); // 553 é de outro grupo
        ValidarCartoes([c]).Select(e => e.Mensagem).Should().Equal(MsgTipoCartao);
    }

    // ── Referência ──

    [Fact]
    public void VALCR01_DataCadastroPosteriorAHoje_Recusa_HojeAceita()
    {
        ValidarDataCadastro(Hoje.AddDays(1), Hoje).Should()
            .Be("A data cadastro da referência deve ser MENOR ou IGUAL a data atual '31/12/2026'.");
        ValidarDataCadastro(Hoje, Hoje).Should().BeNull();
        ValidarDataCadastro(null, Hoje).Should().BeNull();
    }

    [Fact]
    public void VALCR02_TipoENomeObrigatorios()
    {
        var r = ParaEntidade(Id, new SalvarClienteReferenciaDto());
        ValidarReferencias([r], Hoje).Select(e => e.Mensagem).Should().BeEquivalentTo([MsgTipoReferencia, MsgNomeReferencia]);
    }

    [Fact]
    public void CLD4_ReferenciaBemEParenteRepetidos_Aceitos()
    {
        var r = new ClienteReferencia { TipoReferencia = TipoReferencia.Comercial, Nome = "A", Telefone = "1" };
        ValidarReferencias([r, new ClienteReferencia { TipoReferencia = TipoReferencia.Comercial, Nome = "A", Telefone = "1" }], Hoje)
            .Should().BeEmpty();
        var b = new ClienteBem { IdTipoBem = 3, Descricao = "Casa", SituacaoBem = SituacaoClienteBem.Quitado };
        ValidarBens([b, new ClienteBem { IdTipoBem = 3, Descricao = "Casa", SituacaoBem = SituacaoClienteBem.Quitado }]).Should().BeEmpty();
        var p = new ClienteParente { TipoParente = TipoParente.Dependente, GrauParente = GrauParente.Filho, Nome = "A" };
        ValidarParentes([p, new ClienteParente { TipoParente = TipoParente.Dependente, GrauParente = GrauParente.Filho, Nome = "A" }], Hoje)
            .Should().BeEmpty();
    }

    // ── Bem ──

    [Fact]
    public void VALCB01_ValorNegativo_Recusa_ZeroAceita()
    {
        ValidarBens([new ClienteBem { IdTipoBem = 3, Descricao = "D", SituacaoBem = SituacaoClienteBem.Outros, Valor = -1 }])
            .Select(e => e.Mensagem).Should().Equal("Valor inválido.\r\nValor fora da faixa permitida.");
        ValidarBens([new ClienteBem { IdTipoBem = 3, Descricao = "D", SituacaoBem = SituacaoClienteBem.Outros, Valor = 0 }])
            .Should().BeEmpty();
    }

    [Fact]
    public void VALCB02_Obrigatorios_EValorVazioGravaZero()
    {
        var b = ParaEntidade(Id, new SalvarClienteBemDto());
        b.Valor.Should().Be(0m);
        ValidarBens([b]).Select(e => e.Mensagem).Should().BeEquivalentTo([MsgTipoBem, MsgDescricaoBem, MsgSituacaoBem]);
    }

    [Fact]
    public async Task VALCB03_TipoDeBemInexistente_Recusa()
    {
        var erros = await Gravar(new SalvarClienteDto
        { Bens = [new() { IdTipoBem = 99, Descricao = "Casa", Valor = 1m, SituacaoBem = 548 }] });
        erros.Select(e => e.Mensagem).Should().Equal(MsgTipoBemNaoEncontrado);
    }

    // ── Parente ──

    [Fact]
    public void VALCP01_NascimentoHojeOuDepois_Recusa()
    {
        var p = new ClienteParente { TipoParente = TipoParente.Outros, GrauParente = GrauParente.Outros, Nome = "A", DataNascimento = Hoje };
        ValidarParentes([p], Hoje).Select(e => e.Mensagem).Should()
            .Equal("A data nascimento '31/12/2026' informada deve ser INFERIOR a data atual (31/12/2026).");
        p.DataNascimento = Hoje.AddDays(-1);
        ValidarParentes([p], Hoje).Should().BeEmpty();
    }

    [Fact]
    public void VALCP02_TipoGrauENomeObrigatorios()
    {
        var p = ParaEntidade(Id, new SalvarClienteParenteDto());
        ValidarParentes([p], Hoje).Select(e => e.Mensagem).Should().BeEquivalentTo([MsgTipoParente, MsgGrauParente, MsgNomeParente]);
    }

    // ── Sócio ──

    [Fact]
    public void VALCS01_02_NomeECpfRepetidos_AsMensagensDoLegado()
    {
        ClienteSocio S(string n, string? cpf) => new() { Nome = n, Cpf = cpf };
        SocioRepetido([S("Ana", null), S("ANA", null)], 1).Should().Be("Este nome já foi informado.");
        SocioRepetido([S("Ana", "52998224725"), S("Bia", "52998224725")], 1).Should().Be("Este CPF já foi informado");
        SocioRepetido([S("Ana", "52998224725"), S("ana", "52998224725")], 1).Should().Be("Este nome com o CPF já foram informados.");
        SocioRepetido([S("Ana", "52998224725"), S("Bia", null)], 1).Should().BeNull();
    }

    [Fact]
    public void VALCS03_CpfInvalido_Par03Desligado_Recusa_Ligado_Aceita()
    {
        var s = new ClienteSocio { Nome = "A", Cpf = "11111111112" };
        ValidarSocios([s], aceitaCpfInvalido: false, Hoje).Select(e => e.Mensagem).Should().Equal("CNPJ ou CPF inválido.");
        ValidarSocios([s], aceitaCpfInvalido: true, Hoje).Should().BeEmpty();
    }

    [Theory]
    [InlineData(-0.01, true)]
    [InlineData(0, false)]
    [InlineData(100, false)]
    [InlineData(100.01, true)]
    public void VALCS05_ParticipacaoForaDe0a100_Recusa(double valor, bool recusa)
    {
        var erros = ValidarSocios([new ClienteSocio { Nome = "A", Participacao = (decimal)valor }], false, Hoje);
        (erros.Count == 1 && erros[0].Mensagem == MsgValorForaFaixa).Should().Be(recusa);
        if (!recusa) erros.Should().BeEmpty();
    }

    [Fact]
    public void VALCS06_07_NascimentoENomeObrigatorio()
    {
        ValidarSocios([new ClienteSocio { Nome = "", DataNascimento = Hoje.AddDays(1) }], false, Hoje).Select(e => e.Mensagem)
            .Should().BeEquivalentTo([MsgNomeSocio,
                "A data nascimento '01/01/2027' informada deve ser INFERIOR a data atual (31/12/2026)."]);
    }

    [Fact]
    public void OPCS01_SocioNovo_AtivoLigadoEAssinaDesligado_CpfSoDigitos()
    {
        var dto = new SalvarClienteSocioDto();
        dto.Ativo.Should().BeTrue();
        dto.Assina.Should().BeFalse();
        ParaEntidade(Id, new SalvarClienteSocioDto { Cpf = "529.982.247-25" }).Cpf.Should().Be("52998224725");
    }

    [Theory]
    [InlineData("False", true)]
    [InlineData(null, true)]
    [InlineData("True", false)]
    public async Task VALCS03_Servidor_LeOPar03(string? par03, bool recusa)
    {
        Par03(par03);
        var erros = await Gravar(new SalvarClienteDto { Socios = [new() { Nome = "A", Cpf = "11111111112" }] });
        erros.Any(e => e.Mensagem == EntidadeTelefoneContatoService.MsgCpfInvalido).Should().Be(recusa);
    }

    // ── Gravação (OP-CL2-01..05) ──

    [Fact]
    public async Task OPCL201_IncluiAsCincoListas_ComOsSequenciaisDaClasse()
    {
        (await Gravar(Completo())).Should().BeEmpty();

        _context.ClientesCartao.Single().Should().BeEquivalentTo(new { IdCliente = Id, TipoCartao = TipoCartao.Debito, Nome = "Visa" });
        _context.ClientesReferencia.Single().Telefone.Should().Be("6533334444");
        _context.ClientesBem.Single().Valor.Should().Be(150000m);
        _context.ClientesParente.Single().GrauParente.Should().Be(GrauParente.Filho);
        _context.ClientesSocio.Single().Should().BeEquivalentTo(new { Cpf = "52998224725", Ativo = true, Assina = false });
        _sequenciais.Should().Equal(SeqCartao, SeqReferencia, SeqBem, SeqParente, SeqSocio);
    }

    [Fact]
    public async Task OPCL201_AlteraExcluiEIncluiNaMesmaGravacao()
    {
        await Gravar(new SalvarClienteDto { Cartoes = [new() { TipoCartao = 563, Nome = "Visa" }, new() { TipoCartao = 564, Nome = "Master" }] });
        var gravados = _context.ClientesCartao.AsNoTracking().OrderBy(c => c.IdClienteCartao).ToList();

        (await Gravar(new SalvarClienteDto
        {
            Cartoes = [new() { IdClienteCartao = gravados[0].IdClienteCartao, TipoCartao = 564, Nome = "Visa Ouro" },
                       new() { TipoCartao = 563, Nome = "Elo" }],
        })).Should().BeEmpty();

        var agora = _context.ClientesCartao.AsNoTracking().OrderBy(c => c.IdClienteCartao).ToList();
        agora.Select(c => c.Nome).Should().Equal("Visa Ouro", "Elo");
        agora[0].IdClienteCartao.Should().Be(gravados[0].IdClienteCartao);
        agora[0].TipoCartao.Should().Be(TipoCartao.Credito);
        agora.Should().NotContain(c => c.IdClienteCartao == gravados[1].IdClienteCartao);
    }

    [Fact]
    public async Task OPCL201_IdDeOutroCliente_ContaComoLinhaNova()
    {
        _context.Entidades.Add(new Entidade { IdEntidade = 501, Nome = "Outro", IsCliente = true });
        _context.Clientes.Add(EntidadeClienteService.ClienteNovo(501));
        _context.ClientesCartao.Add(new ClienteCartao { IdClienteCartao = 77, IdCliente = 501, TipoCartao = TipoCartao.Debito, Nome = "Do outro" });
        _context.SaveChanges();
        _context.ChangeTracker.Clear();

        (await Gravar(new SalvarClienteDto { Cartoes = [new() { IdClienteCartao = 77, TipoCartao = 563, Nome = "Meu" }] })).Should().BeEmpty();

        _context.ClientesCartao.AsNoTracking().Single(c => c.IdClienteCartao == 77).Nome.Should().Be("Do outro");
        _context.ClientesCartao.AsNoTracking().Single(c => c.IdCliente == Id).IdClienteCartao.Should().NotBe(77);
    }

    [Fact]
    public async Task OPCL202_TextoSoComEspacos_GravaNulo()
    {
        await Gravar(new SalvarClienteDto
        { Referencias = [new() { TipoReferencia = 556, Nome = "A", Telefone = "  ", Observacao = " " }] });
        var r = _context.ClientesReferencia.Single();
        r.Telefone.Should().BeNull();
        r.Observacao.Should().BeNull();
    }

    [Fact]
    public async Task OPCL205_ListaNula_NaoMexe_ListaVazia_ExcluiTudo()
    {
        await Gravar(Completo());

        (await Gravar(new SalvarClienteDto { Profissao = "Outra" })).Should().BeEmpty(); // listas nulas
        _context.ClientesCartao.Count().Should().Be(1);
        _context.ClientesSocio.Count().Should().Be(1);

        (await Gravar(new SalvarClienteDto { Cartoes = [], Socios = [] })).Should().BeEmpty();
        _context.ClientesCartao.Count().Should().Be(0);
        _context.ClientesSocio.Count().Should().Be(0);
        _context.ClientesBem.Count().Should().Be(1);
    }

    [Fact]
    public async Task OPCL2_ErroNumaLista_NadaEGravado()
    {
        var dto = Completo() with { Socios = [new() { Nome = "" }] };
        (await Gravar(dto)).Select(e => e.Mensagem).Should().Equal(MsgNomeSocio);
        _context.Clientes.Count().Should().Be(0);
        _context.ClientesCartao.Count().Should().Be(0);
    }

    [Fact]
    public async Task OPCL203_TirarOPapel_ExcluiAsListasEOCliente()
    {
        await Gravar(Completo());

        (await Svc().SincronizarAsync(Id, false, null)).Should().BeEmpty();
        _context.ChangeTracker.Clear();

        _context.Clientes.Count().Should().Be(0);
        _context.ClientesCartao.Count().Should().Be(0);
        _context.ClientesReferencia.Count().Should().Be(0);
        _context.ClientesBem.Count().Should().Be(0);
        _context.ClientesParente.Count().Should().Be(0);
        _context.ClientesSocio.Count().Should().Be(0);
    }

    [Fact]
    public async Task Leitura_DevolveAsListasGravadas_ClienteNovoComListasVazias()
    {
        var novo = await Svc().ObterAsync(0);
        novo.Cartoes.Should().BeEmpty();
        novo.Socios.Should().BeEmpty();

        await Gravar(Completo());
        var d = await Svc().ObterAsync(Id);
        d.Cartoes!.Single().Nome.Should().Be("Visa");
        d.Referencias!.Single().TipoReferencia.Should().Be(553);
        d.Bens!.Single().SituacaoBem.Should().Be(548);
        d.Parentes!.Single().TipoParente.Should().Be(558);
        d.Socios!.Single().Cpf.Should().Be("52998224725");
    }
}
