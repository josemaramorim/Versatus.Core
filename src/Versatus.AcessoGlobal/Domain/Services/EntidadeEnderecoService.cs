using Microsoft.EntityFrameworkCore;
using Versatus.AcessoGlobal.Domain.DTOs;
using Versatus.AcessoGlobal.Domain.Entities;
using Versatus.AcessoGlobal.Domain.Location;
using Versatus.AcessoGlobal.Domain.Repositories;
using Versatus.AcessoGlobal.Infrastructure;
using Versatus.Framework.Context;
using Versatus.Framework.Validation;

namespace Versatus.AcessoGlobal.Domain.Services;

/// <summary>Endereço já usado numa venda (VAL-EN-14). SQL Server: VENDOCUMENTO; nos testes de unidade, simulado.</summary>
public interface IEnderecoUsoVenda
{
    Task<bool> UsadoAsync(int idEntidadeEndereco, CancellationToken cancellationToken = default);
}

/// <summary>
/// Regras dos endereços da Entidade — docs/spec_entidade_enderecos.md v1.0. Legado: EntidadeEndereco.cs,
/// EntidadeEnderecoLista.cs, Endereco.GetEndereco, FEntidadeEndereco.ValidarEndereco e FEntidade.PermiteExcluirEndereco.
/// </summary>
public class EntidadeEnderecoService
{
    // ── Mensagens do legado, copiadas como estão ──
    public const string MsgEntregaPadraoInativo = "Para o endereço do tipo 'Entrega' definido como padrão, este endereço deve estar ativo. Verifique."; // VAL-EN-01
    public const string MsgLogradouro = "O logradouro deve conter no mínimo 1 caractere."; // VAL-EN-02
    public const string MsgBairroOutraCidade = "O bairro '{0}' informado NÃO pertence a cidade selecionada."; // VAL-EN-05
    public const string MsgSemComercial = "Deve ser informado endereço do tipo 'Comercial/Residencial' e ativo.\r\n"; // VAL-EN-10
    public const string MsgMaisDeUmComercial = "Deve ser informado apenas um endereço do tipo 'Comercial/Residencial'.\r\n"; // VAL-EN-11
    public const string MsgMaisDeUmaEntregaPadrao = "Deve ser informado apenas um endereço do tipo 'Entrega' marcado como padrão.\r\n"; // VAL-EN-12
    public const string MsgBairroBloquear = "Deve ser informado bairro para o(s) endereço(s) ."; // VAL-EN-13
    public const string MsgBairroAviso = "Para esta entidade, é recomendável que seja informado o bairro no(s) endereço(s)."; // VAL-EN-13
    public const string MsgEmUsoVenda = "O endereço selecionado não pode ser excluído.\r\nEste endereço já sendo utilizado na venda, portanto SOMENTE é possível INATIVAR ou INSERIR novo endereço."; // VAL-EN-14

    /// <summary>Parâmetros (Regra 21, spec §4).</summary>
    public const string ParAcaoBairro = "AcaoBairroEntidade";
    public const string ParTipoLogradouroPadrao = "TipoLogradouroPadrao";
    public const string ParSugerirCepFilial = "SugerirCepFilialEnderecoEntidade";

    /// <summary>TipoValidacaoCampo (GLOTIPOENUMERADO 1159). Sem valor o legado lê 0, que age como Avisar.</summary>
    public enum AcaoBairro { NaoValidar, Avisar, BloquearSalvar }

    private readonly AcessoGlobalReadDbContext _read;
    private readonly IParametroRepository _parametros;
    private readonly IContextoExecucao _contexto;
    private readonly IEnderecoUsoVenda _usoVenda;

    public EntidadeEnderecoService(AcessoGlobalReadDbContext read, IParametroRepository parametros, IContextoExecucao contexto,
        IEnderecoUsoVenda usoVenda)
    {
        _read = read;
        _parametros = parametros;
        _contexto = contexto;
        _usoVenda = usoVenda;
    }

    // ── Parâmetros ──

    /// <summary>ParametroValor.GetEnumerator: o nome do valor, sem diferenciar maiúsculas; outro valor vale 0 (= Avisar).</summary>
    public static AcaoBairro LerAcaoBairro(string? valor) =>
        string.Equals(valor?.Trim(), "NaoValidar", StringComparison.OrdinalIgnoreCase) ? AcaoBairro.NaoValidar
        : string.Equals(valor?.Trim(), "BloquearSalvar", StringComparison.OrdinalIgnoreCase) ? AcaoBairro.BloquearSalvar
        : AcaoBairro.Avisar;

    private async Task<string?> ParametroAsync(string chave, CancellationToken ct) =>
        await _parametros.GetParametroValorAsync(chave, _contexto.IdEmpresa, _contexto.IdFilial, ct);

    public async Task<AcaoBairro> AcaoBairroAsync(CancellationToken ct = default) => LerAcaoBairro(await ParametroAsync(ParAcaoBairro, ct));

    /// <summary>TipoLogradouroPadrao (lookup): o id, ou null sem valor.</summary>
    public async Task<int?> TipoLogradouroPadraoAsync(CancellationToken ct = default) =>
        int.TryParse(await ParametroAsync(ParTipoLogradouroPadrao, ct), out var id) && id > 0 ? id : null;

    private async Task<bool> SugerirCepFilialAsync(CancellationToken ct)
    {
        var v = await ParametroAsync(ParSugerirCepFilial, ct);
        return string.Equals(v, "true", StringComparison.OrdinalIgnoreCase) || v == "1"; // banco grava "True"/"False"
    }

    // ── Diálogo: novo endereço e troca do CEP ou da cidade (OP-EN-01, 03, 04, 05) ──

    /// <summary>Endereço que está sendo editado, só com os campos que OP-EN-03/04/05 leem ou mudam.</summary>
    public record EnderecoEdicao(string? Cep, int IdCidade, int? IdTipoLogradouro, string? Logradouro, string? Complemento, int? IdBairro);

    /// <summary>
    /// EntidadeEndereco.SetEndereco do legado, sem banco: <paramref name="cidade"/> e <paramref name="endereco"/> são o
    /// que Endereco.GetEndereco achou. Troca do CEP: setCep = falso, setCidade = verdadeiro. Troca da cidade: setCep =
    /// CEP vazio, setCidade = falso (o bairro já foi limpo pelo setter da cidade).
    /// </summary>
    public static EnderecoEdicao AplicarSugestao(EnderecoEdicao atual, bool trocouCep, Cidade? cidade, Endereco? endereco, int? tipoPadrao)
    {
        var setCidade = trocouCep;
        var setCep = !trocouCep && string.IsNullOrEmpty(atual.Cep);

        var idCidadeSel = 0;
        int? idBairro = null;
        var log = atual.Logradouro;
        var compl = atual.Complemento;
        var idTipoLog = atual.IdTipoLogradouro is > 0 ? atual.IdTipoLogradouro : tipoPadrao; // OP-EN-05
        string? cepSel;

        if (endereco == null)
        {
            if (cidade == null)
                cepSel = atual.Cep;
            else
            {
                idCidadeSel = cidade.IdCidade;
                cepSel = cidade.Cep;
            }
        }
        else
        {
            idCidadeSel = endereco.IdCidade ?? 0;
            cepSel = endereco.Cep;
            if (setCidade) // só carrega os demais dados quando informou o CEP
            {
                if (endereco.IdTipoLogradouro != null) idTipoLog = endereco.IdTipoLogradouro;
                log = endereco.Logradouro;
                idBairro = endereco.IdBairroInicial;
                compl = endereco.Complemento;
            }
        }

        return atual with
        {
            IdTipoLogradouro = idTipoLog,
            Logradouro = log,
            Complemento = compl,
            IdCidade = setCidade ? idCidadeSel : atual.IdCidade,
            IdBairro = setCidade ? idBairro : atual.IdBairro,
            Cep = setCep ? cepSel : atual.Cep,
        };
    }

    /// <summary>Endereco.GetEndereco: a cidade (ativa) pelo id e/ou CEP; depois o endereço da base pela cidade e/ou CEP.</summary>
    private async Task<(Cidade?, Endereco?)> BuscarAsync(string? cep, int idCidade, CancellationToken ct)
    {
        cep = string.IsNullOrEmpty(cep) ? null : cep.Trim();
        var qc = _read.Cidades.AsNoTracking().Where(c => c.Ativo);
        if (idCidade > 0) qc = qc.Where(c => c.IdCidade == idCidade);
        if (cep != null) qc = qc.Where(c => c.Cep == cep);
        var cidade = await qc.OrderBy(c => c.IdCidade).FirstOrDefaultAsync(ct);
        if (cidade != null)
        {
            idCidade = cidade.IdCidade;
            if (cep == null) cep = cidade.Cep;
        }

        var qe = _read.Enderecos.AsNoTracking();
        if (idCidade > 0) qe = qe.Where(e => e.IdCidade == idCidade);
        if (!string.IsNullOrEmpty(cep)) qe = qe.Where(e => e.Cep == cep);
        var endereco = await qe.OrderBy(e => e.IdEndereco).FirstOrDefaultAsync(ct);
        return (cidade, endereco);
    }

    /// <summary>OP-EN-03 (trocou o CEP) e OP-EN-04 (trocou a cidade), com OP-EN-05.</summary>
    public async Task<EnderecoSugestaoDto> SugerirAsync(EnderecoEdicao atual, bool trocouCep, CancellationToken ct = default)
    {
        atual = atual with { Cep = SoDigitos(atual.Cep) };
        if (!trocouCep) atual = atual with { IdBairro = null }; // setter IdCidade: limpa o bairro
        var tipoPadrao = await TipoLogradouroPadraoAsync(ct);
        EnderecoEdicao novo;
        if (trocouCep ? string.IsNullOrEmpty(atual.Cep) : atual.IdCidade <= 0)
            novo = atual; // o legado só procura com CEP informado / cidade > 0
        else
        {
            var (cidade, endereco) = await BuscarAsync(trocouCep ? atual.Cep : (string.IsNullOrEmpty(atual.Cep) ? null : atual.Cep),
                trocouCep ? 0 : atual.IdCidade, ct);
            novo = AplicarSugestao(atual, trocouCep, cidade, endereco, tipoPadrao);
        }
        return await DescreverAsync(novo, ct);
    }

    /// <summary>
    /// OP-EN-01: novo endereço. Com SugerirCepFilialEnderecoEntidade, copia o CEP do endereço comercial da filial logada
    /// (ou a cidade, sem CEP) e aplica OP-EN-03/04 (EntidadeEndereco.AssimilarEnderecoFilial).
    /// </summary>
    public async Task<EnderecoSugestaoDto> NovoAsync(CancellationToken ct = default)
    {
        var vazio = new EnderecoEdicao(null, 0, null, null, null, null);
        if (!await SugerirCepFilialAsync(ct))
            return await DescreverAsync(vazio, ct);

        var filial = await _read.EntidadeEnderecos.AsNoTracking()
            .Where(e => e.IdEntidade == _contexto.IdFilial && e.TipoEndereco == EnderecoTipo.ComercialResidencial)
            .OrderBy(e => e.IdEntidadeEndereco).FirstOrDefaultAsync(ct);
        if (filial == null)
            return await DescreverAsync(vazio, ct);

        return !string.IsNullOrEmpty(filial.Cep)
            ? await SugerirAsync(vazio with { Cep = filial.Cep }, trocouCep: true, ct)
            : await SugerirAsync(vazio with { IdCidade = filial.IdCidade }, trocouCep: false, ct);
    }

    private async Task<EnderecoSugestaoDto> DescreverAsync(EnderecoEdicao e, CancellationToken ct)
    {
        var cidade = e.IdCidade > 0
            ? await _read.Cidades.AsNoTracking().Where(c => c.IdCidade == e.IdCidade)
                .Select(c => new { c.Descricao, c.Uf, Pais = c.Pais != null ? c.Pais.Descricao : null }).FirstOrDefaultAsync(ct)
            : null;
        var bairro = e.IdBairro is > 0
            ? await _read.Bairros.AsNoTracking().Where(b => b.IdBairro == e.IdBairro).Select(b => b.Descricao).FirstOrDefaultAsync(ct)
            : null;
        var tipo = e.IdTipoLogradouro is > 0
            ? await _read.TiposLogradouro.AsNoTracking().Where(t => t.IdTipoLogradouro == e.IdTipoLogradouro).Select(t => t.Descricao).FirstOrDefaultAsync(ct)
            : null;
        return new EnderecoSugestaoDto(e.Cep, e.IdCidade, e.IdTipoLogradouro, e.Logradouro, e.Complemento, e.IdBairro,
            cidade?.Descricao, cidade?.Uf, cidade?.Pais, bairro, tipo);
    }

    // ── Gravação (OP-EN-10..12, VAL-EN-01, 02, 05..07, 10..14) ──

    public static string? SoDigitos(string? cep) => cep == null ? null : new string(cep.Where(char.IsDigit).ToArray());

    /// <summary>OP-EN-10 — EntidadeEndereco.SetEnderecoCompleto: bairro e logradouro com letra ou número (Funcoes.VerificarStringCaracterValido).</summary>
    public static bool EnderecoCompleto(EntidadeEndereco e)
    {
        if (e.IdBairro == null) return false;
        var s = e.Logradouro?.Trim();
        if (string.IsNullOrEmpty(s)) return false;
        return s.Count(char.IsLetterOrDigit) > 0;
    }

    /// <summary>Dto → endereço (OP-EN-11: logradouro sem espaços nas pontas; CEP só com dígitos).</summary>
    public static EntidadeEndereco ParaEntidade(int idEntidade, SalvarEntidadeEnderecoDto d) => new()
    {
        IdEntidadeEndereco = d.IdEntidadeEndereco ?? 0,
        IdEntidade = idEntidade,
        TipoEndereco = (EnderecoTipo)d.TipoEndereco,
        Ativo = d.Ativo,
        Padrao = d.Padrao,
        Cep = SoDigitos(d.Cep) ?? string.Empty,
        IdCidade = d.IdCidade ?? 0,
        IdTipoLogradouro = d.IdTipoLogradouro ?? 0,
        Logradouro = string.IsNullOrEmpty(d.Logradouro) ? d.Logradouro : d.Logradouro.Trim(),
        Numero = d.Numero,
        Complemento = CadastroRegras.Opcional(d.Complemento),
        IdBairro = d.IdBairro is > 0 ? d.IdBairro : null,
        CaixaPostal = CadastroRegras.Opcional(d.CaixaPostal),
    };

    /// <summary>Regras de cada endereço: VAL-EN-01, 02, 05, 06 e 07 (o servidor repete as do diálogo).</summary>
    public async Task<List<ValidationError>> ValidarItensAsync(IReadOnlyList<EntidadeEndereco> enderecos, CancellationToken ct = default)
    {
        var erros = new List<ValidationError>();
        foreach (var e in enderecos)
        {
            if (!Enum.IsDefined(e.TipoEndereco)) // Regra 19: só 10, 11, 12, 327
                erros.Add(new ValidationError("TipoEndereco", CadastroRegras.MsgObrigatorio("Tipo de endereço")));
            if (e.TipoEndereco == EnderecoTipo.Entrega && e.Padrao && !e.Ativo)
                erros.Add(new ValidationError("Ativo", MsgEntregaPadraoInativo));
            if (string.IsNullOrEmpty(e.Logradouro))
                erros.Add(new ValidationError("Logradouro", MsgLogradouro));

            AddSe(erros, CadastroRegras.Obrigatorio("Cep", "CEP", e.Cep));
            AddSe(erros, CadastroRegras.Tamanho("Cep", "CEP", e.Cep, 8));
            AddSe(erros, CadastroRegras.Tamanho("Logradouro", "Logradouro", e.Logradouro, 60));
            AddSe(erros, CadastroRegras.Tamanho("Complemento", "Complemento", e.Complemento, 60));
            AddSe(erros, CadastroRegras.Tamanho("CaixaPostal", "Caixa postal", e.CaixaPostal, 10));

            if (e.IdCidade <= 0)
                erros.Add(new ValidationError("IdCidade", CadastroRegras.MsgObrigatorio("Cidade")));
            else if (!await _read.Cidades.AsNoTracking().AnyAsync(c => c.IdCidade == e.IdCidade, ct))
                erros.Add(new ValidationError("IdCidade", CadastroRegras.MsgNaoCadastrado("Cidade")));

            if (e.IdTipoLogradouro <= 0)
                erros.Add(new ValidationError("IdTipoLogradouro", CadastroRegras.MsgObrigatorio("Tipo de logradouro")));
            else if (!await _read.TiposLogradouro.AsNoTracking().AnyAsync(t => t.IdTipoLogradouro == e.IdTipoLogradouro, ct))
                erros.Add(new ValidationError("IdTipoLogradouro", CadastroRegras.MsgNaoCadastrado("Tipo de logradouro")));

            if (e.IdBairro != null)
            {
                var bairro = await _read.Bairros.AsNoTracking().Where(b => b.IdBairro == e.IdBairro)
                    .Select(b => new { b.IdCidade, b.Descricao }).FirstOrDefaultAsync(ct);
                if (bairro == null)
                    erros.Add(new ValidationError("IdBairro", CadastroRegras.MsgNaoCadastrado("Bairro")));
                else if (e.IdCidade > 0 && bairro.IdCidade != e.IdCidade)
                    erros.Add(new ValidationError("IdBairro", string.Format(MsgBairroOutraCidade, bairro.Descricao)));
            }
        }
        return erros;
    }

    private static void AddSe(List<ValidationError> erros, ValidationError? e)
    {
        if (e != null) erros.Add(e);
    }

    /// <summary>
    /// VAL-EN-10..13 — EntidadeEnderecoLista.ValidarEnderecoEntidade: uma mensagem só, montada como no legado. Devolve
    /// também o aviso do bairro (Avisar ou sem valor).
    /// </summary>
    public static (string? Erro, string? Aviso) ValidarLista(IEnumerable<EntidadeEndereco> enderecos, AcaoBairro acao)
    {
        int comercial = 0, entregaPadrao = 0, semBairro = 0;
        foreach (var e in enderecos.Where(x => x.Ativo))
        {
            if (acao != AcaoBairro.NaoValidar && e.IdBairro == null) semBairro++;
            if (e.TipoEndereco == EnderecoTipo.ComercialResidencial)
            {
                comercial++;
                continue;
            }
            if (e.TipoEndereco == EnderecoTipo.Entrega && e.Padrao) entregaPadrao++;
        }

        string? msg = null, aviso = null;
        if (comercial == 0) msg += MsgSemComercial;
        if (comercial > 1) msg += MsgMaisDeUmComercial;
        if (entregaPadrao > 1) msg += MsgMaisDeUmaEntregaPadrao;
        if (semBairro > 0)
        {
            if (acao == AcaoBairro.BloquearSalvar) msg += MsgBairroBloquear;
            else aviso = MsgBairroAviso;
        }
        return (msg, aviso);
    }

    /// <summary>VAL-EN-14 (EN-D5): endereço gravado tirado da lista, mas já usado numa venda.</summary>
    public async Task<string?> MotivoNaoExcluirAsync(int idEntidadeEndereco, CancellationToken ct = default) =>
        await _usoVenda.UsadoAsync(idEntidadeEndereco, ct) ? MsgEmUsoVenda : null;
}
