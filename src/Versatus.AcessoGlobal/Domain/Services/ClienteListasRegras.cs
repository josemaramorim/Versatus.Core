using System.Globalization;
using Versatus.AcessoGlobal.Domain.DTOs;
using Versatus.AcessoGlobal.Domain.Entities;
using Versatus.Framework.Validation;
using Versatus.SharedKernel.Enums;

namespace Versatus.AcessoGlobal.Domain.Services;

/// <summary>
/// Regras das cinco listas do cliente, sem banco — docs/spec_entidade_cliente_parte2.md v1.0. Legado: ClienteCartao.cs,
/// ClienteReferencia.cs, ClienteBem.cs, ClienteParente.cs e ClienteSocio.cs (setters), GlobalUtil.ValidarDataInformadaDataAtual
/// e AcessoGlobalFactory.ValidacaoCpfCnpj. O diálogo da tela confere as mesmas regras (CL2-D5).
/// </summary>
public static class ClienteListasRegras
{
    // ── Mensagens do legado, copiadas como estão ──
    // Parte 3 — aba Filial (spec_entidade_cliente_parte3)
    public const string MsgFilialRepetida = "Esta filial já foi informada.";                                         // VAL-CF-01
    public const string MsgFilialAlterada = "Não é permitido alterar a filial após ter sido salva.";                  // VAL-CF-02
    public const string MsgFilialSemAcesso =
        "O usuário {0} não tem acesso à filial {1}; a filial não pode ser retirada do cliente.";                     // VAL-CF-03 (CL3-D2)
    public const string MsgFilialObrigatoria = "Deve ser informada a filial.";                                      // VAL-CF-04
    public const string MsgFilialNaoCadastrada = "A filial informada não está cadastrada.";                         // VAL-CF-04
    public const string MsgFilialLogada =
        "A filial logada não pode ser retirada do cliente; entre em outra filial para retirá-la.";                  // CL3-D1

    /// <summary>VAL-CF-04 (obrigatória) e VAL-CF-01 (repetida), na ordem da grade.</summary>
    public static List<ValidationError> ValidarFiliais(IReadOnlyList<SalvarClienteFilialDto> filiais)
    {
        var erros = new List<ValidationError>();
        if (filiais.Any(f => f.IdFilial is not > 0))
            erros.Add(new ValidationError("Filiais.IdFilial", MsgFilialObrigatoria));
        if (filiais.Where(f => f.IdFilial > 0).GroupBy(f => f.IdFilial).Any(g => g.Count() > 1))
            erros.Add(new ValidationError("Filiais.IdFilial", MsgFilialRepetida));
        return erros;
    }

    public const string MsgCartaoRepetido = "Este tipo de cartão com o nome já foram informados.";                     // VAL-CC-01
    public const string MsgDataCadastro = "A data cadastro da referência deve ser MENOR ou IGUAL a data atual '{0}'.";  // VAL-CR-01
    public const string MsgValorForaFaixa = "Valor inválido.\r\nValor fora da faixa permitida.";                       // VAL-CB-01 / VAL-CS-05
    public const string MsgSocioNomeRepetido = "Este nome já foi informado.";                                          // VAL-CS-01
    public const string MsgSocioCpfRepetido = "Este CPF já foi informado";                                             // VAL-CS-02
    public const string MsgSocioNomeCpfRepetido = "Este nome com o CPF já foram informados.";                         // VAL-CS-02

    // ── Mensagens novas (CL2-D3: obrigatórios que no legado davam erro de banco) ──
    public const string MsgTipoCartao = "Deve ser informado o tipo do cartão.";
    public const string MsgNomeCartao = "Deve ser informado o nome do cartão.";
    public const string MsgTipoReferencia = "Deve ser informado o tipo da referência.";
    public const string MsgNomeReferencia = "Deve ser informado o nome da referência.";
    public const string MsgTipoBem = "Deve ser informado o tipo do bem.";
    public const string MsgDescricaoBem = "Deve ser informada a descrição do bem.";
    public const string MsgSituacaoBem = "Deve ser informada a situação do bem.";
    public const string MsgTipoBemNaoEncontrado = "Tipo de bem não encontrado.";                                       // VAL-CB-03
    public const string MsgTipoParente = "Deve ser informado o tipo do parente.";
    public const string MsgGrauParente = "Deve ser informado o grau do parente.";
    public const string MsgNomeParente = "Deve ser informado o nome do parente.";
    public const string MsgNomeSocio = "Deve ser informado o nome do sócio.";

    // ── Enumerados (GLOTIPOENUMERADO, Regra 19) ──
    public const int GrupoTipoCartao = 562;
    public const int GrupoTipoReferencia = 552;
    public const int GrupoSituacaoBem = 547;
    public const int GrupoTipoParente = 557;
    public const int GrupoGrauParente = 572;

    // ── Sequenciais (OP-CL2-01, tipo Geral) ──
    public const string SeqCartao = "ClienteCartao";
    public const string SeqReferencia = "ClienteReferencia";
    public const string SeqBem = "ClienteBem";
    public const string SeqParente = "ClienteParente";
    public const string SeqSocio = "ClienteSocio";

    private static readonly CultureInfo PtBr = new("pt-BR");

    private static string? Texto(string? v) => EntidadeTelefoneContatoService.Texto(v);   // OP-CL2-02

    /// <summary>Código do enum: só um dos códigos do grupo (Regra 19); fora dele ou vazio = 0, que cai no obrigatório.</summary>
    private static T Codigo<T>(int? codigo) where T : struct, Enum =>
        codigo is int c && Enum.IsDefined(typeof(T), c) ? (T)Enum.ToObject(typeof(T), c) : default;

    private static bool Informado<T>(T valor) where T : struct, Enum => Enum.IsDefined(typeof(T), valor);

    // ── Conversões ──

    public static ClienteCartao ParaEntidade(int idCliente, SalvarClienteCartaoDto d) => new()
    {
        IdClienteCartao = d.IdClienteCartao ?? 0, IdCliente = idCliente,
        TipoCartao = Codigo<TipoCartao>(d.TipoCartao), Nome = Texto(d.Nome) ?? string.Empty,
    };

    public static ClienteReferencia ParaEntidade(int idCliente, SalvarClienteReferenciaDto d) => new()
    {
        IdClienteReferencia = d.IdClienteReferencia ?? 0, IdCliente = idCliente,
        TipoReferencia = Codigo<TipoReferencia>(d.TipoReferencia), Nome = Texto(d.Nome) ?? string.Empty,
        Telefone = Texto(d.Telefone), DataCadastro = d.DataCadastro?.Date, Observacao = Texto(d.Observacao),
    };

    /// <summary>CL2-D3: valor vazio grava 0 (no legado é double, nunca nulo).</summary>
    public static ClienteBem ParaEntidade(int idCliente, SalvarClienteBemDto d) => new()
    {
        IdClienteBem = d.IdClienteBem ?? 0, IdCliente = idCliente, IdTipoBem = d.IdTipoBem ?? 0,
        Descricao = Texto(d.Descricao) ?? string.Empty, Valor = d.Valor ?? 0m,
        SituacaoBem = Codigo<SituacaoClienteBem>(d.SituacaoBem), Observacao = Texto(d.Observacao),
    };

    public static ClienteParente ParaEntidade(int idCliente, SalvarClienteParenteDto d) => new()
    {
        IdClienteParente = d.IdClienteParente ?? 0, IdCliente = idCliente,
        TipoParente = Codigo<TipoParente>(d.TipoParente), GrauParente = Codigo<GrauParente>(d.GrauParente),
        Nome = Texto(d.Nome) ?? string.Empty, DataNascimento = d.DataNascimento?.Date, Telefone = Texto(d.Telefone),
        Renda = d.Renda, Observacao = Texto(d.Observacao),
    };

    public static ClienteSocio ParaEntidade(int idCliente, SalvarClienteSocioDto d) => new()
    {
        IdClienteSocio = d.IdClienteSocio ?? 0, IdCliente = idCliente, Nome = Texto(d.Nome) ?? string.Empty,
        Cpf = EntidadeTelefoneContatoService.SoDigitos(d.Cpf), Rg = Texto(d.Rg), DataNascimento = d.DataNascimento?.Date,
        Assina = d.Assina, Participacao = d.Participacao, Ativo = d.Ativo,
    };

    public static SalvarClienteCartaoDto ParaDto(ClienteCartao c) => new()
    { IdClienteCartao = c.IdClienteCartao, TipoCartao = (int)c.TipoCartao, Nome = c.Nome };

    public static SalvarClienteReferenciaDto ParaDto(ClienteReferencia c) => new()
    {
        IdClienteReferencia = c.IdClienteReferencia, TipoReferencia = (int)c.TipoReferencia, Nome = c.Nome,
        Telefone = c.Telefone, DataCadastro = c.DataCadastro, Observacao = c.Observacao,
    };

    public static SalvarClienteBemDto ParaDto(ClienteBem c) => new()
    {
        IdClienteBem = c.IdClienteBem, IdTipoBem = c.IdTipoBem, Descricao = c.Descricao, Valor = c.Valor,
        SituacaoBem = (int)c.SituacaoBem, Observacao = c.Observacao,
    };

    public static SalvarClienteParenteDto ParaDto(ClienteParente c) => new()
    {
        IdClienteParente = c.IdClienteParente, TipoParente = (int)c.TipoParente, GrauParente = (int)c.GrauParente,
        Nome = c.Nome, DataNascimento = c.DataNascimento, Telefone = c.Telefone, Renda = c.Renda, Observacao = c.Observacao,
    };

    public static SalvarClienteSocioDto ParaDto(ClienteSocio c) => new()
    {
        IdClienteSocio = c.IdClienteSocio, Nome = c.Nome, Cpf = c.Cpf, Rg = c.Rg, DataNascimento = c.DataNascimento,
        Assina = c.Assina, Participacao = c.Participacao, Ativo = c.Ativo,
    };

    // ── Cartão (VAL-CC-01..02) ──

    public static List<ValidationError> ValidarCartoes(IReadOnlyList<ClienteCartao> lista)
    {
        var erros = new List<ValidationError>();
        for (var i = 0; i < lista.Count; i++)
        {
            var c = lista[i];
            if (!Informado(c.TipoCartao)) erros.Add(new("Cartoes.TipoCartao", MsgTipoCartao));
            if (string.IsNullOrEmpty(c.Nome)) erros.Add(new("Cartoes.Nome", MsgNomeCartao));
            else if (Informado(c.TipoCartao) && lista.Take(i).Any(o => o.TipoCartao == c.TipoCartao
                         && string.Equals(o.Nome, c.Nome, StringComparison.OrdinalIgnoreCase)))
                erros.Add(new("Cartoes.Nome", MsgCartaoRepetido));
            AddSe(erros, CadastroRegras.Tamanho("Cartoes.Nome", "Nome", c.Nome, 30));
        }
        return erros;
    }

    // ── Referência (VAL-CR-01..02; repetição desligada no legado — CL2-D4) ──

    public static string? ValidarDataCadastro(DateTime? data, DateTime hoje) =>
        data is DateTime d && d.Date > hoje.Date ? string.Format(MsgDataCadastro, hoje.ToString("dd/MM/yyyy", PtBr)) : null;

    public static List<ValidationError> ValidarReferencias(IReadOnlyList<ClienteReferencia> lista, DateTime hoje)
    {
        var erros = new List<ValidationError>();
        foreach (var r in lista)
        {
            if (!Informado(r.TipoReferencia)) erros.Add(new("Referencias.TipoReferencia", MsgTipoReferencia));
            if (string.IsNullOrEmpty(r.Nome)) erros.Add(new("Referencias.Nome", MsgNomeReferencia));
            var data = ValidarDataCadastro(r.DataCadastro, hoje);
            if (data != null) erros.Add(new("Referencias.DataCadastro", data));
            AddSe(erros, CadastroRegras.Tamanho("Referencias.Nome", "Nome", r.Nome, 50));
            AddSe(erros, CadastroRegras.Tamanho("Referencias.Telefone", "Telefone", r.Telefone, 30));
        }
        return erros;
    }

    // ── Bem (VAL-CB-01..02; VAL-CB-03 no serviço; repetição desligada no legado — CL2-D4) ──

    public static List<ValidationError> ValidarBens(IReadOnlyList<ClienteBem> lista)
    {
        var erros = new List<ValidationError>();
        foreach (var b in lista)
        {
            if (b.IdTipoBem <= 0) erros.Add(new("Bens.IdTipoBem", MsgTipoBem));
            if (string.IsNullOrEmpty(b.Descricao)) erros.Add(new("Bens.Descricao", MsgDescricaoBem));
            if (!Informado(b.SituacaoBem)) erros.Add(new("Bens.SituacaoBem", MsgSituacaoBem));
            if (b.Valor < 0) erros.Add(new("Bens.Valor", MsgValorForaFaixa));
            AddSe(erros, CadastroRegras.Tamanho("Bens.Descricao", "Descrição", b.Descricao, 50));
        }
        return erros;
    }

    // ── Parente (VAL-CP-01..02; repetição desligada no legado — CL2-D4) ──

    public static List<ValidationError> ValidarParentes(IReadOnlyList<ClienteParente> lista, DateTime hoje)
    {
        var erros = new List<ValidationError>();
        foreach (var p in lista)
        {
            if (!Informado(p.TipoParente)) erros.Add(new("Parentes.TipoParente", MsgTipoParente));
            if (!Informado(p.GrauParente)) erros.Add(new("Parentes.GrauParente", MsgGrauParente));
            if (string.IsNullOrEmpty(p.Nome)) erros.Add(new("Parentes.Nome", MsgNomeParente));
            var nascimento = EntidadeTelefoneContatoService.ValidarNascimento(p.DataNascimento, hoje);
            if (nascimento != null) erros.Add(new("Parentes.DataNascimento", nascimento));
            AddSe(erros, CadastroRegras.Tamanho("Parentes.Nome", "Nome", p.Nome, 50));
            AddSe(erros, CadastroRegras.Tamanho("Parentes.Telefone", "Telefone", p.Telefone, 30));
        }
        return erros;
    }

    // ── Sócio (VAL-CS-01..03 e 05..07) ──

    /// <summary>VAL-CS-01/02 — ClienteSocio.ValidarSocioUnico: a primeira linha anterior que repete nome ou CPF.</summary>
    public static string? SocioRepetido(IReadOnlyList<ClienteSocio> lista, int indice)
    {
        var s = lista[indice];
        if (string.IsNullOrEmpty(s.Nome) && string.IsNullOrEmpty(s.Cpf)) return null;
        foreach (var o in lista.Take(indice))
        {
            string? msg = null;
            var nome = !string.IsNullOrEmpty(s.Nome) && string.Equals(o.Nome, s.Nome, StringComparison.OrdinalIgnoreCase);
            if (nome) msg = MsgSocioNomeRepetido;
            if (!string.IsNullOrEmpty(s.Cpf) && o.Cpf == s.Cpf)
                msg = nome ? MsgSocioNomeCpfRepetido : MsgSocioCpfRepetido;
            if (msg != null) return msg;
        }
        return null;
    }

    public static List<ValidationError> ValidarSocios(IReadOnlyList<ClienteSocio> lista, bool aceitaCpfInvalido, DateTime hoje)
    {
        var erros = new List<ValidationError>();
        for (var i = 0; i < lista.Count; i++)
        {
            var s = lista[i];
            if (string.IsNullOrEmpty(s.Nome)) erros.Add(new("Socios.Nome", MsgNomeSocio));
            if (!EntidadeTelefoneContatoService.CpfAceito(s.Cpf, aceitaCpfInvalido))
                erros.Add(new("Socios.Cpf", EntidadeTelefoneContatoService.MsgCpfInvalido));
            var repetido = SocioRepetido(lista, i);
            if (repetido != null) erros.Add(new("Socios.Nome", repetido));
            if (s.Participacao is decimal p && (p < 0 || p > 100)) erros.Add(new("Socios.Participacao", MsgValorForaFaixa));
            var nascimento = EntidadeTelefoneContatoService.ValidarNascimento(s.DataNascimento, hoje);
            if (nascimento != null) erros.Add(new("Socios.DataNascimento", nascimento));
            AddSe(erros, CadastroRegras.Tamanho("Socios.Nome", "Nome", s.Nome, 50));
            AddSe(erros, CadastroRegras.Tamanho("Socios.Cpf", "CPF", s.Cpf, 11));
            AddSe(erros, CadastroRegras.Tamanho("Socios.Rg", "RG", s.Rg, 30));
        }
        return erros;
    }

    private static void AddSe(List<ValidationError> erros, ValidationError? e)
    {
        if (e != null) erros.Add(e);
    }
}
