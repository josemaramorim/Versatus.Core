using Versatus.AcessoGlobal.Domain.DTOs;
using Versatus.AcessoGlobal.Domain.Entities;
using Versatus.AcessoGlobal.Domain.Services;
using Versatus.Framework.Validation;
using Xunit;

namespace Versatus.AcessoGlobal.Tests;

/// <summary>
/// docs/spec_entidade_dados_gerais.md v1.1 (RV-39a): códigos dos enumerados (Regra 19), datas, padrões e os
/// parâmetros PAR-42 (SexoPadrao) e PAR-51 (TipoValidacaoInscricaoEstadual), um teste por valor (Regra 21).
/// </summary>
public class EntidadeDadosGeraisTests
{
    private static readonly DateTime Hoje = new(2026, 12, 30);

    private static Entidade Nova(EntidadeTipoPessoa tipo, string nome = "LOJA") => new() { Nome = nome, TipoPessoa = tipo };

    private static List<ValidationError> Aplicar(Entidade e, SalvarEntidadeDto dto, bool inclusao = true, SexoTipo? sexoPadrao = null) =>
        EntidadeDadosGerais.Aplicar(e, dto, 9, inclusao, sexoPadrao, Hoje);

    // ---- Regra 19: códigos do legado (geral/tipoenumerado.cs)

    [Fact]
    public void Regra19_CodigosDosEnumerados_SaoOsDoLegado()
    {
        Assert.Equal(new[] { 199, 200 }, Enum.GetValues<SexoTipo>().Select(v => (int)v));
        Assert.Equal(new[] { 202, 203, 204, 205, 206 }, Enum.GetValues<EstadoCivilTipo>().Select(v => (int)v));
        Assert.Equal(new[] { 192, 193, 194, 844, 2009 }, Enum.GetValues<RegimeTributarioTipo>().Select(v => (int)v));
        Assert.Equal(new[] { 90, 91, 92, 1087 }, Enum.GetValues<EnquadramentoTipo>().Select(v => (int)v));
        Assert.Equal(new[] { 1147, 1148, 1149 }, Enum.GetValues<IndicadorContribuinteICMS>().Select(v => (int)v));
        Assert.Equal(new[] { 94, 95, 96 }, Enum.GetValues<StatusCnpjCpf>().Select(v => (int)v));
        Assert.Equal(new[] { 1160, 1161, 1162 }, Enum.GetValues<TipoValidacaoCampo>().Select(v => (int)v));
    }

    [Fact]
    public void VAL_DG_04_CodigoInvalido_Recusa()
    {
        var erros = Aplicar(Nova(EntidadeTipoPessoa.Fisica), new SalvarEntidadeDto { Nome = "X", Sexo = 1, EstadoCivil = 2 });
        Assert.Equal(new[] { "Código de sexo inválido: 1.", "Código de estado civil inválido: 2." }, erros.Select(e => e.Mensagem));
        var j = Aplicar(Nova(EntidadeTipoPessoa.Juridica), new SalvarEntidadeDto { Nome = "X", TipoPessoa = 3, RegimeTributario = 3, Enquadramento = 4, ContribuinteICMS = 9 });
        Assert.Equal(new[] { "Código de contribuinte ICMS inválido: 9.", "Código de regime tributário inválido: 3.", "Código de enquadramento inválido: 4." },
            j.Select(e => e.Mensagem));
    }

    [Fact]
    public void Fisica_GravaTodosOsCampos()
    {
        var e = Nova(EntidadeTipoPessoa.Fisica);
        var erros = Aplicar(e, new SalvarEntidadeDto
        {
            Nome = "X", Cpf = "52998224725", Rg = "123", OrgaoEmissorRg = " SSP ", Sexo = 200, EstadoCivil = 203,
            DataNascimento = new DateTime(1990, 5, 1), DataEmissaoRg = new DateTime(2005, 1, 2), IdGrauInstrucao = 4,
            IdCidadeNascimento = 77, IdNaturezaJuridica = 22, AnexarBoletoEmailNfe = true,
        });
        Assert.Empty(erros);
        var f = e.PessoaFisica!;
        Assert.Equal((SexoTipo.Feminino, EstadoCivilTipo.Casado, "SSP", 4, 77), (f.Sexo!.Value, f.EstadoCivil!.Value, f.OrgaoEmissorRg, f.IdGrauInstrucao!.Value, f.IdCidadeNascimento!.Value));
        Assert.Equal((22, true), (e.IdNaturezaJuridica!.Value, e.AnexarBoletoEmailNfe));
        Assert.Null(e.PessoaJuridica);
    }

    // ---- OP-DG-01 contribuinte padrão

    [Theory]
    [InlineData(2, false, 1149)]
    [InlineData(2, true, 1147)]
    [InlineData(3, false, 1147)]
    public void OP_DG_01_ContribuintePadrao_PeloTipoDePessoa(int tipo, bool fisicaTipoJuridica, int esperado)
    {
        var e = Nova((EntidadeTipoPessoa)tipo);
        Aplicar(e, new SalvarEntidadeDto { Nome = "LOJA", TipoPessoa = tipo, FisicaTipoJuridica = fisicaTipoJuridica, ContribuinteICMS = 0 });
        Assert.Equal(esperado, (int)e.ContribuinteICMS);
    }

    [Fact]
    public void OP_DG_01_ContribuinteInformado_Prevalece()
    {
        var e = Nova(EntidadeTipoPessoa.Juridica);
        Aplicar(e, new SalvarEntidadeDto { Nome = "LOJA", TipoPessoa = 3, ContribuinteICMS = 1148 });
        Assert.Equal(IndicadorContribuinteICMS.Isento, e.ContribuinteICMS);
    }

    // ---- OP-DG-03 razão social

    [Fact]
    public void OP_DG_03_Juridica_NomeERazaoSocialNaoSeTrocam()
    {
        var e = Nova(EntidadeTipoPessoa.Juridica, "FANTASIA");
        Aplicar(e, new SalvarEntidadeDto { Nome = "FANTASIA", TipoPessoa = 3, RazaoSocial = "LOJA LTDA", RegimeTributario = 192, Enquadramento = 91 });
        Assert.Equal("FANTASIA", e.Nome);
        Assert.Equal(("LOJA LTDA", RegimeTributarioTipo.Simples, EnquadramentoTipo.MicroEmpresa),
            (e.PessoaJuridica!.RazaoSocial, e.PessoaJuridica.RegimeTributario!.Value, e.PessoaJuridica.Enquadramento!.Value));
    }

    [Fact]
    public void OP_DG_03_RazaoSocialVazia_GravaONome()
    {
        var e = Nova(EntidadeTipoPessoa.Juridica, "FANTASIA");
        Aplicar(e, new SalvarEntidadeDto { Nome = "FANTASIA", TipoPessoa = 3, RazaoSocial = "  " });
        Assert.Equal("FANTASIA", e.PessoaJuridica!.RazaoSocial);
    }

    [Fact]
    public void FisicaComCaracteristicaDeJuridica_GravaAsDuas_SemCnpj()
    {
        var e = Nova(EntidadeTipoPessoa.Fisica, "JOSE");
        Aplicar(e, new SalvarEntidadeDto { Nome = "JOSE", FisicaTipoJuridica = true, RazaoSocial = "JOSE ME", Cnpj = "11222333000181" });
        Assert.True(e.PessoaFisica!.FisicaTipoJuridica);
        Assert.Equal("JOSE ME", e.PessoaJuridica!.RazaoSocial);
        Assert.Null(e.PessoaJuridica.Cnpj);
    }

    [Fact]
    public void FisicaSemCaracteristica_DescartaAJuridica()
    {
        var e = Nova(EntidadeTipoPessoa.Fisica);
        e.PessoaJuridica = new DadosPessoaJuridica { IdEntidade = 9, RazaoSocial = "VELHA" };
        Aplicar(e, new SalvarEntidadeDto { Nome = "X" }, inclusao: false);
        Assert.Null(e.PessoaJuridica);
    }

    // ---- VAL-DG-01..03 datas

    [Fact]
    public void VAL_DG_01_NascimentoHojeOuDepois_Recusa()
    {
        var erros = Aplicar(Nova(EntidadeTipoPessoa.Fisica), new SalvarEntidadeDto { Nome = "X", DataNascimento = Hoje });
        Assert.Equal("A data nascimento '30/12/2026' informada deve ser INFERIOR a data atual (30/12/2026).", Assert.Single(erros).Mensagem);
    }

    [Fact]
    public void VAL_DG_02_EmissaoAntesDoNascimento_Recusa()
    {
        var erros = Aplicar(Nova(EntidadeTipoPessoa.Fisica), new SalvarEntidadeDto
            { Nome = "X", DataNascimento = new DateTime(2000, 1, 10), DataEmissaoRg = new DateTime(1999, 1, 1) });
        Assert.Equal("A data emissão RG '01/01/1999' informada deve ser SUPERIOR a data de nascimento (10/01/2000).", Assert.Single(erros).Mensagem);
    }

    [Fact]
    public void VAL_DG_03_EmissaoHojeOuDepois_Recusa()
    {
        var erros = Aplicar(Nova(EntidadeTipoPessoa.Fisica), new SalvarEntidadeDto { Nome = "X", DataEmissaoRg = Hoje.AddDays(1) });
        Assert.Equal("A data emissão RG '31/12/2026' informada deve ser INFERIOR a data atual (30/12/2026).", Assert.Single(erros).Mensagem);
    }

    // ---- PAR-42 SexoPadrao (lido pelo nome)

    [Theory]
    [InlineData("Masculino", SexoTipo.Masculino)]
    [InlineData("feminino", SexoTipo.Feminino)]
    [InlineData(null, null)]
    [InlineData("", null)]
    [InlineData("199", null)]
    public void Par42_SexoPadrao_LidoPeloNome(string? valor, SexoTipo? esperado) =>
        Assert.Equal(esperado, EntidadeDadosGerais.LerSexoPadrao(valor));

    [Fact]
    public void Par42_SexoPadrao_SoNaInclusaoESemSexoInformado()
    {
        var nova = Nova(EntidadeTipoPessoa.Fisica);
        Aplicar(nova, new SalvarEntidadeDto { Nome = "X" }, inclusao: true, SexoTipo.Feminino);
        Assert.Equal(SexoTipo.Feminino, nova.PessoaFisica!.Sexo);

        var informado = Nova(EntidadeTipoPessoa.Fisica);
        Aplicar(informado, new SalvarEntidadeDto { Nome = "X", Sexo = 199 }, inclusao: true, SexoTipo.Feminino);
        Assert.Equal(SexoTipo.Masculino, informado.PessoaFisica!.Sexo);

        var alteracao = Nova(EntidadeTipoPessoa.Fisica);
        Aplicar(alteracao, new SalvarEntidadeDto { Nome = "X" }, inclusao: false, SexoTipo.Feminino);
        Assert.Null(alteracao.PessoaFisica!.Sexo);
    }

    // ---- VAL-DG-06 / PAR-51 TipoValidacaoInscricaoEstadual

    private static (List<ValidationError> Erros, Entidade E) Ie(string? par51, string? ie = null,
        IndicadorContribuinteICMS contrib = IndicadorContribuinteICMS.Contribuinte, EntidadeTipoPessoa tipo = EntidadeTipoPessoa.Juridica)
    {
        var e = Nova(tipo);
        e.InscricaoEstadual = ie;
        e.ContribuinteICMS = contrib;
        var erros = new List<ValidationError>();
        EntidadeDadosGerais.ValidarInscricaoEstadual(e, par51, erros);
        return (erros, e);
    }

    [Fact]
    public void Par51_NaoValidar_Passa()
    {
        var (erros, e) = Ie("NaoValidar");
        Assert.Empty(erros);
        Assert.Null(e.MensagemValidacaoIE);
    }

    [Fact]
    public void Par51_Avisar_GravaComAviso()
    {
        var (erros, e) = Ie("Avisar");
        Assert.Empty(erros);
        Assert.Equal(EntidadeDadosGerais.MsgIeAvisar, e.MensagemValidacaoIE);
    }

    [Theory]
    [InlineData("BloquearSalvar")]
    [InlineData(null)]
    [InlineData("1161")]
    public void Par51_BloquearSemValorOuNumero_Recusa(string? valor) =>
        Assert.Equal(EntidadeDadosGerais.MsgIeRecusar, Assert.Single(Ie(valor).Erros).Mensagem);

    [Fact]
    public void Par51_SoConfereContribuinteDeJuridicaComInscricaoVazia()
    {
        Assert.Empty(Ie(null, ie: "123456").Erros);
        Assert.Empty(Ie(null, contrib: IndicadorContribuinteICMS.NaoContribuinte).Erros);
        Assert.Empty(Ie(null, tipo: EntidadeTipoPessoa.Fisica).Erros);
    }

    [Fact]
    public void Ie_Isento_ViraISENTO()
    {
        var (erros, e) = Ie(null, ie: "", contrib: IndicadorContribuinteICMS.Isento);
        Assert.Empty(erros);
        Assert.Equal("ISENTO", e.InscricaoEstadual);
    }

    [Theory]
    [InlineData("ABC", "Deve ser informado para inscrição estadual somente caracteres numéricos.")]
    [InlineData("1", "Deve ser informado no mínimo 2 e no máximo 14 caracteres numéricos para inscrição estadual.")]
    public void Ie_Formato_ComoNoLegado(string ie, string msg) =>
        Assert.Equal(msg, Assert.Single(Ie("NaoValidar", ie).Erros).Mensagem);

    // ---- VAL-DG-07 e-mails

    [Fact]
    public void VAL_DG_07_Emails_NaOrdemDoLegado()
    {
        var e = Nova(EntidadeTipoPessoa.Fisica);
        e.Email = "a@b.com.br;c@d.com";
        e.EmailNFE = "nfe@";
        e.EmailCompra = "compra";
        var erros = new List<ValidationError>();
        EntidadeDadosGerais.ValidarEmails(e, erros);
        Assert.Equal(new[]
        {
            "O endereço de e-mail informado 'compra' não está preenchido corretamente.",
            "O endereço de e-mail informado 'nfe@' não está preenchido corretamente.",
        }, erros.Select(x => x.Mensagem));
    }

    [Theory]
    [InlineData(null, EntidadeDadosGerais.TipoValidacaoLida.Zero)]
    [InlineData("naovalidar", EntidadeDadosGerais.TipoValidacaoLida.NaoValidar)]
    [InlineData("Avisar", EntidadeDadosGerais.TipoValidacaoLida.Avisar)]
    [InlineData("BLOQUEARSALVAR", EntidadeDadosGerais.TipoValidacaoLida.BloquearSalvar)]
    [InlineData("1162", EntidadeDadosGerais.TipoValidacaoLida.Zero)]
    public void TipoValidacao_LidoPeloNome(string? valor, EntidadeDadosGerais.TipoValidacaoLida esperado) =>
        Assert.Equal(esperado, EntidadeDadosGerais.LerTipoValidacao(valor));
}
