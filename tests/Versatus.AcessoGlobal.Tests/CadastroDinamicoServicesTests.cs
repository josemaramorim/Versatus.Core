using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Moq;
using Versatus.AcessoGlobal.Domain.DTOs;
using Versatus.AcessoGlobal.Domain.Location;
using Versatus.AcessoGlobal.Domain.Services;
using Versatus.AcessoGlobal.Infrastructure;
using Versatus.Framework.Context;
using Versatus.Framework.Sequences;
using Xunit;

namespace Versatus.AcessoGlobal.Tests;

/// <summary>
/// spec docs/spec_cadastro_dinamico.md v1.0 — País (VAL-PA-01..04), Estado (VAL-ES-01..09, OP-ES-01..03), Tipo de
/// logradouro (VAL-TL-01), comuns (VAL-CD-01, OP-CD-01) e as funções de texto do legado (TextoLegado).
/// </summary>
public class CadastroDinamicoServicesTests : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly AcessoGlobalDbContext _context;
    private readonly AcessoGlobalReadDbContext _read;
    private readonly Mock<IGeradorSequencial> _sequencial = new();
    private readonly Mock<IContextoExecucao> _contexto = new();
    private readonly Mock<IViolacaoChaveEstrangeira> _fk = new();

    public CadastroDinamicoServicesTests()
    {
        _connection = new SqliteConnection("Filename=:memory:;Foreign Keys=True");
        _connection.Open();
        _context = new AcessoGlobalDbContext(new DbContextOptionsBuilder<AcessoGlobalDbContext>().UseSqlite(_connection).Options);
        _context.Database.EnsureCreated();
        _read = new AcessoGlobalReadDbContext(new DbContextOptionsBuilder<AcessoGlobalReadDbContext>().UseSqlite(_connection).Options);

        _contexto.Setup(c => c.IdUsuario).Returns(7);
        _sequencial.Setup(s => s.ProximoAsync("Pais", SequencialTipo.Geral, It.IsAny<CancellationToken>())).ReturnsAsync(4);
        _sequencial.Setup(s => s.ProximoAsync("SequencialEstado", SequencialTipo.Geral, It.IsAny<CancellationToken>())).ReturnsAsync(28);
        _sequencial.Setup(s => s.ProximoAsync("TipoLogradouro", SequencialTipo.Geral, It.IsAny<CancellationToken>())).ReturnsAsync(500);
        _sequencial.Setup(s => s.ProximoAsync("TipoContato", SequencialTipo.Geral, It.IsAny<CancellationToken>())).ReturnsAsync(600);
        _sequencial.Setup(s => s.ProximoAsync("Cnae", SequencialTipo.Geral, It.IsAny<CancellationToken>())).ReturnsAsync(700);
        _sequencial.Setup(s => s.ProximoAsync("TipoEspecificoEntidade", SequencialTipo.Geral, It.IsAny<CancellationToken>())).ReturnsAsync(800);
        _sequencial.Setup(s => s.ProximoAsync("NaturezaJuridica", SequencialTipo.Geral, It.IsAny<CancellationToken>())).ReturnsAsync(900);
        _sequencial.Setup(s => s.ProximoAsync("GrauInstrucao", SequencialTipo.Geral, It.IsAny<CancellationToken>())).ReturnsAsync(950);
        _fk.Setup(f => f.Eh(It.IsAny<DbUpdateException>())).Returns(true); // no SQLite a recusa da FK é outra exceção

        _context.Paises.Add(new Pais { IdPais = 1, Descricao = "Brasil", Abreviacao = "Bra", CodigoBACEN = "1058" });
        _context.Estados.Add(new Estado { Uf = "SP", IdSequencialEstado = 25, Descricao = "São Paulo", CodigoIBGE = "35" });
        _context.Estados.Add(new Estado { Uf = "RJ", IdSequencialEstado = 19, Descricao = "Rio de Janeiro", CodigoIBGE = "33" });
        _context.TiposLogradouro.Add(new TipoLogradouro { IdTipoLogradouro = 1, Descricao = "Rua", Abreviacao = "R" });
        _context.TiposLogradouro.Add(new TipoLogradouro { IdTipoLogradouro = 2, Descricao = "Travessa", Abreviacao = "TV" });
        _context.Cidades.Add(new Cidade { IdCidade = 1, IdPais = 1, Uf = "SP", Descricao = "São Paulo" });
        _context.Enderecos.Add(new Endereco { IdEndereco = 1, IdCidade = 1, IdTipoLogradouro = 1, Cep = "01001000", Complemento = "" });
        _context.SaveChanges();
        _context.ChangeTracker.Clear();
    }

    public void Dispose()
    {
        _read.Dispose();
        _context.Dispose();
        _connection.Dispose();
    }

    private PaisService Pais() => new(_context, _read, _sequencial.Object, _contexto.Object, _fk.Object);
    private EstadoService Estado() => new(_context, _read, _sequencial.Object, _contexto.Object, _fk.Object);
    private TipoLogradouroService TipoLogradouro() => new(_context, _read, _sequencial.Object, _contexto.Object, _fk.Object);
    private TipoContatoService TipoContato() => new(_context, _read, _sequencial.Object, _contexto.Object, _fk.Object);
    private CnaeService Cnae() => new(_context, _read, _sequencial.Object, _contexto.Object, _fk.Object);
    private TipoEspecificoEntidadeService TipoEspecifico() => new(_context, _read, _sequencial.Object, _contexto.Object, _fk.Object);
    private NaturezaJuridicaService Natureza() => new(_context, _read, _sequencial.Object, _contexto.Object, _fk.Object);
    private GrauInstrucaoService Grau() => new(_context, _read, _sequencial.Object, _contexto.Object, _fk.Object);

    private static SalvarEstadoDto Uf(string uf, string descricao = "Paraná", string ibge = "41", bool tecnico = false, bool registro = false) =>
        new(uf, descricao, ibge, tecnico, registro, true);

    // ── TextoLegado (Funcoes.cs) ──────────────────────────────────────────────

    [Theory]
    [InlineData("  São-Paulo.  ", "SaoPaulo")]
    [InlineData("a\r\nb", "a b")]
    [InlineData("Ação, ç", "Acao c")]
    [InlineData("“M”–™", "M")]
    [InlineData("", "")]
    [InlineData(null, "")]
    public void TextoLegado_ReplaceClearString_ComoNoLegado(string? entrada, string esperado) =>
        Assert.Equal(esperado, TextoLegado.ReplaceClearString(entrada, true, true, true));

    [Theory]
    [InlineData("12 34", true)]
    [InlineData("", true)]
    [InlineData("12a", false)]
    public void TextoLegado_ValidarStringNumerica(string s, bool esperado) => Assert.Equal(esperado, TextoLegado.ValidarStringNumerica(s));

    [Theory]
    [InlineData("S P", true)]
    [InlineData("S1", false)]
    public void TextoLegado_ValidarStringLetra(string s, bool esperado) => Assert.Equal(esperado, TextoLegado.ValidarStringLetra(s));

    // ── País ──────────────────────────────────────────────────────────────────

    [Theory]
    [InlineData("", "1058", "O campo Descrição é obrigatório")]                          // VAL-PA-01
    [InlineData("Argentina", "", PaisService.MsgBacenVazio)]                            // VAL-PA-02
    [InlineData("Argentina", "063", PaisService.MsgBacenTamanho)]                       // VAL-PA-03
    [InlineData("Argentina", "06a3", PaisService.MsgBacenNumerico)]                     // VAL-PA-04
    public async Task Pais_Regras(string descricao, string bacen, string mensagem)
    {
        var r = await Pais().CriarAsync(new SalvarPaisDto(descricao, "Arg", bacen, true));
        Assert.False(r.IsSuccess);
        Assert.Equal(mensagem, r.Errors[0].Mensagem);
    }

    [Fact]
    public async Task Pais_Tamanho_VAL_CD_01()
    {
        var r = await Pais().CriarAsync(new SalvarPaisDto("Argentina", "Arge", "0639", true));
        Assert.Equal("O campo Abreviação deve ter no máximo 3 caracteres.", r.Errors[0].Mensagem);
    }

    [Fact]
    public async Task Pais_Inclusao_SequencialEAuditoria()
    {
        var r = await Pais().CriarAsync(new SalvarPaisDto("Argentina", "", "0639", true));
        Assert.True(r.IsSuccess);
        var p = await _read.Paises.AsNoTracking().SingleAsync(x => x.IdPais == 4);
        Assert.Equal(7, p.IdUsuarioInclusao);
        Assert.NotNull(p.HoraInclusao);
        Assert.Null(p.Abreviacao); // vazio vira null
    }

    [Fact]
    public async Task Pais_Alteracao_GravaAuditoriaDeAlteracao()
    {
        var r = await Pais().AtualizarAsync(1, new SalvarPaisDto("Brasil", "BRA", "1058", true));
        Assert.True(r.IsSuccess);
        var p = await _read.Paises.AsNoTracking().SingleAsync(x => x.IdPais == 1);
        Assert.Equal("BRA", p.Abreviacao);
        Assert.Equal(7, p.IdUsuarioAlteracao);
    }

    [Fact]
    public async Task Pais_ExclusaoEmUso_OP_CD_01()
    {
        var r = await Pais().ExcluirAsync(1); // a Cidade 1 usa o país 1
        Assert.False(r.IsSuccess);
        Assert.Equal(CadastroRegras.MsgEmUso, r.Errors[0].Mensagem);
        Assert.True(await _read.Paises.AnyAsync(x => x.IdPais == 1));
    }

    // ── Estado ────────────────────────────────────────────────────────────────

    [Fact]
    public async Task Estado_VAL_ES_01_RegistroSemTecnico()
    {
        var r = await Estado().CriarAsync(Uf("PR", tecnico: false, registro: true));
        Assert.Equal(EstadoService.MsgRegistroSemTecnico, r.Errors[0].Mensagem);
    }

    [Theory]
    [InlineData("P", "Deve ser informado no mínimo 2 caracteres para descrição do estado.")]   // VAL-ES-02
    [InlineData("-.", "Deve ser informado no mínimo 2 caracteres para descrição do estado.")]
    public async Task Estado_VAL_ES_02_DescricaoLimpa(string descricao, string mensagem)
    {
        var r = await Estado().CriarAsync(Uf("PR", descricao));
        Assert.Equal(mensagem, r.Errors[0].Mensagem);
    }

    [Theory]
    [InlineData("P1", "A UF deve conter somente letras.")]           // VAL-ES-03
    [InlineData("PRX", "A UF (PRX) deve conter 2 caracteres.")]     // VAL-ES-04
    [InlineData("sp", "A UF (SP) informada já está cadastrada. Verifique.")] // VAL-ES-05 (já em maiúsculas, OP-ES-01)
    public async Task Estado_RegrasDaUf_NaInclusao(string uf, string mensagem)
    {
        var r = await Estado().CriarAsync(Uf(uf));
        Assert.Equal(mensagem, r.Errors[0].Mensagem);
    }

    [Fact]
    public async Task Estado_VAL_ES_06_NaoAlteraAUf()
    {
        var r = await Estado().AtualizarAsync("SP", Uf("SX", "São Paulo", "35"));
        Assert.Equal(EstadoService.MsgUfAlterada, r.Errors[0].Mensagem);
    }

    [Fact]
    public async Task Estado_Alteracao_MesmaUfEmMinusculas_Passa()
    {
        var r = await Estado().AtualizarAsync("SP", Uf("sp", "São Paulo", "35"));
        Assert.True(r.IsSuccess);
        Assert.Equal(7, (await _read.Estados.AsNoTracking().SingleAsync(e => e.Uf == "SP")).IdUsuarioAlteracao);
    }

    [Theory]
    [InlineData("4", EstadoService.MsgIbgeTamanho)]      // VAL-ES-07
    [InlineData("4a", EstadoService.MsgIbgeNumerico)]    // VAL-ES-08
    [InlineData("", "O campo Cód. IBGE é obrigatório")]  // VAL-ES-09 (coluna NOT NULL)
    public async Task Estado_RegrasDoIbge(string ibge, string mensagem)
    {
        var r = await Estado().CriarAsync(Uf("PR", ibge: ibge));
        Assert.Equal(mensagem, r.Errors[0].Mensagem);
    }

    [Fact]
    public async Task Estado_Inclusao_MaiusculasSequencialEAuditoria_OP_ES_01()
    {
        var r = await Estado().CriarAsync(Uf("pr"));
        Assert.True(r.IsSuccess);
        var e = await _read.Estados.AsNoTracking().SingleAsync(x => x.Uf == "PR");
        Assert.Equal(28, e.IdSequencialEstado);
        Assert.Equal(7, e.IdUsuarioInclusao);
    }

    [Fact]
    public async Task Estado_OP_ES_02_DesmarcarTecnicoDesmarcaRegistro()
    {
        var e = new Estado { ExigeRegistroSistema = true };
        EstadoService.Aplicar(e, Uf("PR", tecnico: false, registro: false), inclusao: true);
        Assert.False(e.ExigeRegistroSistema);

        EstadoService.Aplicar(e, Uf("PR", tecnico: true, registro: true), inclusao: true);
        Assert.True(e.ExigeRegistroSistema);
    }

    [Fact]
    public async Task Estado_OP_ES_03_Exterior_NaInclusao()
    {
        var r = await Estado().CriarAsync(Uf("XX", "exterior", "11"));
        Assert.True(r.IsSuccess);
        var e = await _read.Estados.AsNoTracking().SingleAsync(x => x.Uf == "EX");
        Assert.Equal("EXTERIOR", e.Descricao);
        Assert.Equal("99", e.CodigoIBGE);
    }

    [Fact]
    public async Task Estado_OP_ES_03_Exterior_NaAlteracao_NaoTroca()
    {
        var r = await Estado().AtualizarAsync("RJ", Uf("RJ", "Exterior", "33"));
        Assert.True(r.IsSuccess);
        Assert.True(await _read.Estados.AnyAsync(x => x.Uf == "RJ" && x.Descricao == "Exterior" && x.CodigoIBGE == "33"));
    }

    [Fact]
    public async Task Estado_ExclusaoEmUso_E_ExclusaoLivre()
    {
        var emUso = await Estado().ExcluirAsync("SP");
        Assert.Equal(CadastroRegras.MsgEmUso, emUso.Errors[0].Mensagem);

        var livre = await Estado().ExcluirAsync("RJ");
        Assert.True(livre.IsSuccess);
        Assert.False(await _read.Estados.AnyAsync(x => x.Uf == "RJ"));
    }

    // ── Tipo de logradouro ────────────────────────────────────────────────────

    [Fact]
    public async Task TipoLogradouro_VAL_TL_01_DescricaoObrigatoria()
    {
        var r = await TipoLogradouro().CriarAsync(new SalvarTipoLogradouroDto(" ", "R", true));
        Assert.Equal("O campo Descrição é obrigatório", r.Errors[0].Mensagem);
    }

    [Fact]
    public async Task TipoLogradouro_Tamanho_VAL_CD_01()
    {
        var r = await TipoLogradouro().CriarAsync(new SalvarTipoLogradouroDto("Alameda", "ALAMED", true));
        Assert.Equal("O campo Abreviação deve ter no máximo 5 caracteres.", r.Errors[0].Mensagem);
    }

    [Fact]
    public async Task TipoLogradouro_InclusaoAlteracaoExclusao()
    {
        var svc = TipoLogradouro();
        Assert.True((await svc.CriarAsync(new SalvarTipoLogradouroDto("Alameda", "AL", true))).IsSuccess);
        Assert.True((await svc.AtualizarAsync(500, new SalvarTipoLogradouroDto("Alameda", "AL", false))).IsSuccess);
        Assert.False((await _read.TiposLogradouro.AsNoTracking().SingleAsync(t => t.IdTipoLogradouro == 500)).Ativo);
        Assert.True((await svc.ExcluirAsync(2)).IsSuccess);

        var emUso = await svc.ExcluirAsync(1); // o endereço 1 usa a Rua
        Assert.Equal(CadastroRegras.MsgEmUso, emUso.Errors[0].Mensagem);
    }

    // ── Tipo de contato (spec_cadastro_tipo_contato) ──────────────────────────

    [Fact]
    public async Task TipoContato_VAL_TC_01_DescricaoObrigatoria()
    {
        var r = await TipoContato().CriarAsync(new SalvarTipoContatoDto("  ", true));
        Assert.False(r.IsSuccess);
        Assert.Equal("O campo Descrição é obrigatório", r.Errors[0].Mensagem);
    }

    [Fact]
    public async Task TipoContato_Tamanho_VAL_CD_01()
    {
        var r = await TipoContato().CriarAsync(new SalvarTipoContatoDto(new string('x', 31), true));
        Assert.Equal("O campo Descrição deve ter no máximo 30 caracteres.", r.Errors[0].Mensagem);
        Assert.True((await TipoContato().CriarAsync(new SalvarTipoContatoDto(new string('x', 30), true))).IsSuccess);
    }

    [Fact]
    public async Task TipoContato_OP_TC_01_InclusaoAlteracaoExclusao_ComAuditoria()
    {
        var svc = TipoContato();
        var criado = await svc.CriarAsync(new SalvarTipoContatoDto("Comercial", true));
        Assert.True(criado.IsSuccess);
        Assert.Equal(600, criado.Value!.IdTipoContato); // sequencial "TipoContato"
        Assert.Equal(7, criado.Value.IdUsuarioInclusao);
        Assert.NotNull(criado.Value.DataInclusao);
        Assert.Null(criado.Value.IdUsuarioAlteracao);

        var alterado = await svc.AtualizarAsync(600, new SalvarTipoContatoDto("Financeiro", false));
        Assert.True(alterado.IsSuccess);
        Assert.Equal(7, alterado.Value!.IdUsuarioAlteracao);
        Assert.NotNull(alterado.Value.DataAlteracao);
        var gravado = await _read.TiposContato.AsNoTracking().SingleAsync(t => t.IdTipoContato == 600);
        Assert.Equal("Financeiro", gravado.Descricao);
        Assert.False(gravado.Ativo);

        Assert.True((await svc.ExcluirAsync(600)).IsSuccess);
        Assert.False(await _read.TiposContato.AnyAsync(t => t.IdTipoContato == 600));
        Assert.False((await svc.ExcluirAsync(600)).IsSuccess); // não encontrado
    }

    [Fact]
    public async Task TipoContato_ListaELookup()
    {
        _context.TiposContato.Add(new TipoContato { IdTipoContato = 1, Descricao = "Comercial" });
        _context.TiposContato.Add(new TipoContato { IdTipoContato = 2, Descricao = "Cobrança", Ativo = false });
        await _context.SaveChangesAsync();

        var svc = TipoContato();
        Assert.Equal(2, (await svc.ListarPaginadoAsync(1, 10, null, null)).Total);
        Assert.Single((await svc.ListarPaginadoAsync(1, 10, null, true)).Items);
        Assert.Contains(await svc.LookupAsync("Comer"), x => x.Id == "1" && x.Descricao == "Comercial");
        Assert.Contains(await svc.LookupAsync("1"), x => x.Id == "1");
        Assert.DoesNotContain(await svc.LookupAsync("Cobr"), x => x.Id == "2"); // só ativos
    }

    // ── CNAE (spec_cadastro_cnae) ─────────────────────────────────────────────

    [Theory]
    [InlineData(" ", "0111301", "O campo Descrição é obrigatório")]                                         // VAL-CN-01
    [InlineData("Cultivo", "", "O campo Classificação é obrigatório")]                                       // VAL-CN-02
    [InlineData("Cultivo", "0111301999", "O campo Classificação deve ter no máximo 9 caracteres.")]           // VAL-CD-01
    [InlineData("Cultivo", "011130", CnaeService.MsgClassificacaoTamanho)]                                   // VAL-CN-03
    [InlineData("Cultivo", "01.11-3", CnaeService.MsgClassificacaoNumerica)]                                 // VAL-CN-04
    [InlineData("Cultivo", "011130A", CnaeService.MsgClassificacaoNumerica)]
    public async Task Cnae_Validacoes_NaOrdemDoLegado(string descricao, string classificacao, string mensagem)
    {
        var r = await Cnae().CriarAsync(new SalvarCnaeDto(descricao, classificacao, true));
        Assert.False(r.IsSuccess);
        Assert.Equal(mensagem, r.Errors[0].Mensagem);
    }

    [Fact]
    public async Task Cnae_VAL_CN_01_DescricaoMaiorQue200()
    {
        var r = await Cnae().CriarAsync(new SalvarCnaeDto(new string('x', 201), "0111301", true));
        Assert.Equal("O campo Descrição deve ter no máximo 200 caracteres.", r.Errors[0].Mensagem);
    }

    [Theory]
    [InlineData("0111301")]
    [InlineData("01113011")]  // o legado só recusa menos de 7; a coluna aceita até 9
    [InlineData("011130111")]
    public async Task Cnae_ClassificacaoDe7a9Digitos_Aceita(string classificacao)
    {
        Assert.True((await Cnae().CriarAsync(new SalvarCnaeDto("Cultivo de arroz", classificacao, true))).IsSuccess);
    }

    [Fact]
    public async Task Cnae_OP_CN_01_03_Auditoria_EClassificacaoAnteriorPreservada()
    {
        _context.Cnaes.Add(new Cnae { IdCnae = 1, Descricao = "Cultivo de arroz", Classificacao = "0111301", ClassificacaoAnterior = "0111201" });
        await _context.SaveChangesAsync();
        _context.ChangeTracker.Clear();
        var svc = Cnae();

        var criado = await svc.CriarAsync(new SalvarCnaeDto("Cultivo de milho", "0111302", true));
        Assert.Equal(700, criado.Value!.IdCnae); // sequencial "Cnae"
        Assert.Equal(7, criado.Value.IdUsuarioInclusao);
        Assert.Null(criado.Value.ClassificacaoAnterior); // inclusão: vazia

        var alterado = await svc.AtualizarAsync(1, new SalvarCnaeDto("Cultivo de arroz irrigado", "0111309", false));
        Assert.True(alterado.IsSuccess);
        Assert.Equal(7, alterado.Value!.IdUsuarioAlteracao);
        var gravado = await _read.Cnaes.AsNoTracking().SingleAsync(c => c.IdCnae == 1);
        Assert.Equal("0111309", gravado.Classificacao);
        Assert.Equal("0111201", gravado.ClassificacaoAnterior); // OP-CN-03: a tela não mexe
        Assert.False(gravado.Ativo);

        Assert.True((await svc.ExcluirAsync(700)).IsSuccess);
        Assert.False((await svc.AtualizarAsync(999, new SalvarCnaeDto("X", "0111301", true))).IsSuccess);
    }

    [Fact]
    public async Task Cnae_CN_D1_Lookup_ClassificacaoEDescricao_IdExatoPrimeiro()
    {
        for (var i = 1; i <= 60; i++)
            _context.Cnaes.Add(new Cnae { IdCnae = i, Descricao = $"Atividade {i}", Classificacao = $"01{i:00000}" });
        _context.Cnaes.Add(new Cnae { IdCnae = 61, Descricao = "Inativo", Classificacao = "9999999", Ativo = false });
        await _context.SaveChangesAsync();
        var svc = Cnae();

        var porId = await svc.LookupAsync("60"); // "60" também está na classificação de outros
        Assert.Equal("60", porId[0].Id);
        Assert.Equal("0100060 - Atividade 60", porId[0].Descricao);
        Assert.Contains(await svc.LookupAsync("Atividade 5"), x => x.Id == "5");
        Assert.Equal("7", (await svc.LookupAsync("0100007"))[0].Id); // achou pela classificação
        Assert.Equal("0100001 - Atividade 1", (await svc.LookupAsync("01"))[0].Descricao); // "01" não é o id 1
        Assert.True((await svc.LookupAsync(null)).Count <= 50);
        Assert.Empty(await svc.LookupAsync("Inativo"));
        Assert.Single((await svc.ListarPaginadoAsync(1, 10, "0100007", null)).Items);
    }

    [Fact]
    public async Task Lookup_TrazSoAtivos_EEstadoPelaUf()
    {
        _context.TiposLogradouro.Add(new TipoLogradouro { IdTipoLogradouro = 3, Descricao = "Rodovia", Ativo = false });
        await _context.SaveChangesAsync();

        Assert.DoesNotContain(await TipoLogradouro().LookupAsync("Rod"), x => x.Id == "3");
        Assert.Contains(await Estado().LookupAsync("SP"), x => x.Id == "SP" && x.Descricao == "São Paulo");
        Assert.Contains(await Pais().LookupAsync("1"), x => x.Id == "1");
    }

    // ── Tipo específico de entidade (spec_cadastro_tipo_especifico) ─────────────

    [Theory]
    [InlineData(" ", 2, "O campo Descrição é obrigatório")]            // VAL-TE-01
    [InlineData("Produtor rural", null, "O campo Disponível pessoa é obrigatório")] // VAL-TE-02 (TE-D2)
    [InlineData("Produtor rural", 0, "O campo Disponível pessoa é obrigatório")]
    [InlineData("Produtor rural", 1, "O campo Disponível pessoa é obrigatório")]   // Regra 19: só 2 ou 3
    [InlineData("Produtor rural", 4, "O campo Disponível pessoa é obrigatório")]
    public async Task TipoEspecifico_Validacoes(string descricao, int? fisicaJuridica, string mensagem)
    {
        var r = await TipoEspecifico().CriarAsync(new SalvarTipoEspecificoEntidadeDto(descricao, true, fisicaJuridica, false));
        Assert.False(r.IsSuccess);
        Assert.Equal(mensagem, r.Errors[0].Mensagem);
    }

    [Fact]
    public async Task TipoEspecifico_VAL_CD_01_DescricaoMaiorQue100()
    {
        var r = await TipoEspecifico().CriarAsync(new SalvarTipoEspecificoEntidadeDto(new string('x', 101), true, 2, false));
        Assert.Equal("O campo Descrição deve ter no máximo 100 caracteres.", r.Errors[0].Mensagem);
    }

    [Theory]
    [InlineData(2, true, true)]   // Física: o "Sugerir" fica como veio
    [InlineData(2, false, false)]
    [InlineData(3, true, false)]  // OP-TE-03: Jurídica desmarca
    [InlineData(3, false, false)]
    public async Task TipoEspecifico_OP_TE_03_JuridicaDesmarcaOSugerir(int fisicaJuridica, bool sugerir, bool esperado)
    {
        var r = await TipoEspecifico().CriarAsync(new SalvarTipoEspecificoEntidadeDto("Produtor rural", true, fisicaJuridica, sugerir));
        Assert.True(r.IsSuccess);
        Assert.Equal(esperado, r.Value!.AutoMarcarEntidadeFisicaJuridica);
        Assert.Equal(fisicaJuridica, r.Value.FisicaJuridica);
    }

    [Fact]
    public async Task TipoEspecifico_OP_TE_01_Auditoria_EAlteracao()
    {
        var svc = TipoEspecifico();
        var criado = await svc.CriarAsync(new SalvarTipoEspecificoEntidadeDto("Produtor rural", true, 2, true));
        Assert.Equal(800, criado.Value!.IdTipoEspecificoEntidade); // sequencial "TipoEspecificoEntidade"
        Assert.Equal(7, criado.Value.IdUsuarioInclusao);
        Assert.NotNull(criado.Value.DataInclusao);

        var alterado = await svc.AtualizarAsync(800, new SalvarTipoEspecificoEntidadeDto("Órgão público", false, 3, true));
        Assert.True(alterado.IsSuccess);
        Assert.Equal(7, alterado.Value!.IdUsuarioAlteracao);
        var gravado = await _read.TiposEspecificoEntidade.AsNoTracking().SingleAsync(t => t.IdTipoEspecificoEntidade == 800);
        Assert.Equal("Órgão público", gravado.Descricao);
        Assert.False(gravado.Ativo);
        Assert.False(gravado.AutoMarcarEntidadeFisicaJuridica);

        Assert.False((await svc.AtualizarAsync(999, new SalvarTipoEspecificoEntidadeDto("X", true, 2, false))).IsSuccess);
        Assert.True((await svc.ExcluirAsync(800)).IsSuccess);
        Assert.False((await svc.ExcluirAsync(800)).IsSuccess);
    }

    [Fact]
    public async Task TipoEspecifico_TE_D3_D4_Lookup_DescricaoEFiltroPorPessoa()
    {
        _context.TiposEspecificoEntidade.Add(new TipoEspecificoEntidade { IdTipoEspecificoEntidade = 1, Descricao = "Produtor rural", FisicaJuridica = Domain.Entities.EntidadeTipoPessoa.Fisica });
        _context.TiposEspecificoEntidade.Add(new TipoEspecificoEntidade { IdTipoEspecificoEntidade = 2, Descricao = "Órgão público", FisicaJuridica = Domain.Entities.EntidadeTipoPessoa.Juridica });
        _context.TiposEspecificoEntidade.Add(new TipoEspecificoEntidade { IdTipoEspecificoEntidade = 3, Descricao = "Produtor inativo", FisicaJuridica = Domain.Entities.EntidadeTipoPessoa.Fisica, Ativo = false });
        await _context.SaveChangesAsync();
        var svc = TipoEspecifico();

        Assert.Equal(2, (await svc.LookupAsync(null, null)).Count);
        Assert.Equal("Produtor rural", Assert.Single(await svc.LookupAsync(null, 2)).Descricao);
        Assert.Equal("2", Assert.Single(await svc.LookupAsync(null, 3)).Id);
        Assert.Equal("2", (await svc.LookupAsync("2", null))[0].Id);
        Assert.Empty(await svc.LookupAsync("público", 2));
        Assert.Empty(await svc.LookupAsync("inativo", null));
        Assert.Single((await svc.ListarPaginadoAsync(1, 10, "Órgão", null)).Items);
    }

    // ── Natureza jurídica e Grau de instrução (spec_cadastro_natureza_grau) ─────

    private async Task SemearEnumeradosNaturezaAsync()
    {
        foreach (var (id, pai) in new[] { (921, 920), (922, 920), (923, 920), (2046, 920), (2047, 920), (2042, 2041), (2045, 2041), (2, 1) })
            _context.TiposEnumerados.Add(new Domain.Entities.TipoEnumerado { IdTipoEnumerado = id, IdTipoEnumeradoPai = pai, Descricao = $"E{id}" });
        await _context.SaveChangesAsync();
        _context.ChangeTracker.Clear();
    }

    [Theory]
    [InlineData(" ", null, 921, null, "O campo Descrição é obrigatório")]                       // VAL-NJ-01
    [InlineData("Órgão", "101-55", 921, null, "O campo Classificação deve ter no máximo 5 caracteres.")] // VAL-CD-01
    [InlineData("Órgão", "101-5", null, null, "O campo Tipo natureza é obrigatório")]           // VAL-NJ-02
    [InlineData("Órgão", "101-5", 2, null, "O campo Tipo natureza é obrigatório")]              // Regra 19: filho de 920
    [InlineData("Órgão", "101-5", 2046, null, "O campo Tipo ente governamental é obrigatório")]  // VAL-NJ-03
    [InlineData("Órgão", "101-5", 2046, 921, "O campo Tipo ente governamental é obrigatório")]   // ente: filho de 2041
    public async Task Natureza_Validacoes(string descricao, string? classificacao, int? tipo, int? ente, string mensagem)
    {
        await SemearEnumeradosNaturezaAsync();
        var r = await Natureza().CriarAsync(new SalvarNaturezaJuridicaDto(descricao, classificacao, true, tipo, ente));
        Assert.False(r.IsSuccess);
        Assert.Equal(mensagem, r.Errors[0].Mensagem);
    }

    [Fact]
    public async Task Natureza_VAL_CD_01_DescricaoMaiorQue100()
    {
        await SemearEnumeradosNaturezaAsync();
        var r = await Natureza().CriarAsync(new SalvarNaturezaJuridicaDto(new string('x', 101), null, true, 921, null));
        Assert.Equal("O campo Descrição deve ter no máximo 100 caracteres.", r.Errors[0].Mensagem);
    }

    [Fact]
    public async Task Natureza_NJ_D1_EnteSoComEntidadeGovernamental_Auditoria_Lookup()
    {
        await SemearEnumeradosNaturezaAsync();
        var svc = Natureza();

        var gov = await svc.CriarAsync(new SalvarNaturezaJuridicaDto("Órgão Público Federal", "101-5", true, 2046, 2042));
        Assert.True(gov.IsSuccess);
        Assert.Equal(900, gov.Value!.IdNaturezaJuridica); // sequencial "NaturezaJuridica"
        Assert.Equal(2042, gov.Value.IdTipoEnteGovernamental);
        Assert.Equal(7, gov.Value.IdUsuarioInclusao);

        // outro tipo: o ente é gravado vazio, mesmo se vier
        var alterado = await svc.AtualizarAsync(900, new SalvarNaturezaJuridicaDto("Sociedade", "", false, 2047, 2042));
        Assert.True(alterado.IsSuccess);
        Assert.Null(alterado.Value!.IdTipoEnteGovernamental);
        Assert.Null(alterado.Value.Classificacao);
        Assert.Equal(7, alterado.Value.IdUsuarioAlteracao);
        Assert.False((await svc.AtualizarAsync(999, new SalvarNaturezaJuridicaDto("X", null, true, 921, null))).IsSuccess);

        _context.NaturezasJuridicas.Add(new NaturezaJuridica { IdNaturezaJuridica = 1, Descricao = "Órgão Executivo", Classificacao = "101-5", TipoNaturezaJuridica = 2046, IdTipoEnteGovernamental = 2042 });
        await _context.SaveChangesAsync();
        var lk = await svc.LookupAsync("101");
        Assert.Equal("101-5 - Órgão Executivo", Assert.Single(lk).Descricao); // NJ-D2; o inativo (900) não aparece
        Assert.Equal("1", (await svc.LookupAsync("1"))[0].Id);
        Assert.Single((await svc.ListarPaginadoAsync(1, 10, "101-5", null)).Items);
        Assert.True((await svc.ExcluirAsync(900)).IsSuccess);
    }

    [Theory]
    [InlineData(" ", "O campo Descrição é obrigatório")]                                    // VAL-GI-01
    public async Task Grau_Validacoes(string descricao, string mensagem)
    {
        var r = await Grau().CriarAsync(new SalvarGrauInstrucaoDto(descricao, 1, true));
        Assert.Equal(mensagem, r.Errors[0].Mensagem);
        Assert.Equal("O campo Descrição deve ter no máximo 50 caracteres.",
            (await Grau().CriarAsync(new SalvarGrauInstrucaoDto(new string('x', 51), 1, true))).Errors[0].Mensagem); // VAL-CD-01
    }

    [Fact]
    public async Task Grau_CRUD_Auditoria_Lookup()
    {
        var svc = Grau();
        var criado = await svc.CriarAsync(new SalvarGrauInstrucaoDto("Ensino médio completo", 7, true));
        Assert.Equal(950, criado.Value!.IdGrauInstrucao); // sequencial "GrauInstrucao"
        Assert.Equal(7, criado.Value.CodigoGrauInstrucao);
        Assert.Equal(7, criado.Value.IdUsuarioInclusao);
        var alterado = await svc.AtualizarAsync(950, new SalvarGrauInstrucaoDto("Superior completo", 9, true));
        Assert.Equal(9, alterado.Value!.CodigoGrauInstrucao);
        Assert.Equal(7, alterado.Value.IdUsuarioAlteracao);
        Assert.Equal("Superior completo", Assert.Single(await svc.LookupAsync("Superior")).Descricao);
        Assert.Single((await svc.ListarPaginadoAsync(1, 10, "Superior", true)).Items);
        Assert.True((await svc.ExcluirAsync(950)).IsSuccess);
        Assert.False((await svc.ExcluirAsync(950)).IsSuccess);
    }
}
