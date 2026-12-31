using Microsoft.EntityFrameworkCore;
using Versatus.AcessoGlobal.Domain.DTOs;
using Versatus.AcessoGlobal.Domain.Entities;
using Versatus.AcessoGlobal.Domain.Repositories;
using Versatus.AcessoGlobal.Infrastructure;
using Versatus.Framework.Context;
using Versatus.Framework.Sequences;
using Versatus.Framework.Validation;
using Versatus.SharedKernel.Enums;

namespace Versatus.AcessoGlobal.Domain.Services;

/// <summary>
/// Papel Cliente da Entidade, parte 1 (campos do cliente, da filial logada e da empresa logada) —
/// docs/spec_entidade_cliente_parte1.md v1.0. Legado: Cliente.cs, ClienteFilial.cs, ClienteEmpresa.cs e a aba Cliente do
/// FEntidade.cs. Usa o contexto de escrita (a mesma transação da Entidade) também nas leituras.
/// </summary>
public class EntidadeClienteService
{
    // ── Mensagens do legado, copiadas como estão ──
    public const string MsgCategoriaSintetica = "Categoria deve ser do tipo 'analítico'.";   // CL-11 (SinteticoAnaliticoLanguage 1)
    public const string MsgProjetoSintetico = "Projetos deve ser do tipo 'analítico'.";      // CL-08 (idem, com IProjetos)

    // ── Mensagens novas ──
    /// <summary>CL-D7: o texto do legado (FEntidade, LanguageManager item 2) está no arquivo de idiomas, que não temos.</summary>
    public const string MsgCondicaoPagamento =
        "A condição de pagamento informada é de pagamento; informe uma de recebimento ou ambas.";
    /// <summary>CL-D6: no legado era só a trava da tela.</summary>
    public const string MsgConceitoTravado =
        "O conceito do cliente não pode ser alterado (parâmetro Bloquear usuário trocar conceito).";
    /// <summary>CL-D3: no legado, sem o objeto da filial logada, a tela não editava os campos da filial.</summary>
    public const string MsgFilialIndisponivel = "Cliente não disponível nesta filial.";

    // ── Parâmetros (Regra 21) ──
    public const string ParBloquearTrocarConceito = "BloquearUsuarioTrocarConceito"; // PAR-04 (Perfil)
    public const string ParConceitoPadrao = "ConceitoPadraoClienteNovo";               // PAR-10 (Perfil)
    public const string ParDisponibilizarClienteFilial = "DisponibilizarClienteFilial"; // PAR-19 (Empresa)
    public const string ParUsaProjeto = "UsaProjeto";                                   // PAR-58 (Filial)

    // ── Enumerados (GLOTIPOENUMERADO, Regra 19) ──
    public const int GrupoTipoFrete = 18;
    public const int GrupoDiaSemana = 163;
    public const int GrupoImovel = 543;
    /// <summary>Registro 0 do GLOTIPOENUMERADO ("Não informado"): o que o banco grava no Imóvel e no Dia cobrança.</summary>
    public const int NaoInformado = 0;

    private const int Analitico = 34;

    private readonly AcessoGlobalDbContext _context;
    private readonly IParametroRepository _parametros;
    private readonly IProjetoConsulta _projetos;
    private readonly IContextoExecucao _contexto;
    private readonly IGeradorSequencial _gerador;

    public EntidadeClienteService(AcessoGlobalDbContext context, IParametroRepository parametros, IProjetoConsulta projetos,
        IContextoExecucao contexto, IGeradorSequencial gerador)
    {
        _context = context;
        _parametros = parametros;
        _projetos = projetos;
        _contexto = contexto;
        _gerador = gerador;
    }

    // ── Parâmetros ──

    private async Task<string?> ParametroAsync(string chave, CancellationToken ct)
    {
        try
        {
            return await _parametros.GetParametroValorAsync(chave, _contexto.IdEmpresa, _contexto.IdFilial, ct);
        }
        catch (NotSupportedException)
        {
            // Nível Perfil ainda não é lido (RV-13): sem valor, como no ParametroService.
            return null;
        }
    }

    public static bool LerBool(string? valor) =>
        string.Equals(valor?.Trim(), "true", StringComparison.OrdinalIgnoreCase) || valor?.Trim() == "1";

    /// <summary>PAR-10 (Lookup): o id do conceito; sem valor ou 0 = sem conceito padrão (Cliente.AmbienteAssimilado).</summary>
    public static int? LerConceitoPadrao(string? valor) => int.TryParse(valor?.Trim(), out var id) && id > 0 ? id : null;

    private sealed record Parametros(bool TravaConceito, int? ConceitoPadrao, bool DisponibilizarFilial, bool UsaProjeto);

    private async Task<Parametros> LerParametrosAsync(CancellationToken ct) => new(
        LerBool(await ParametroAsync(ParBloquearTrocarConceito, ct)),
        LerConceitoPadrao(await ParametroAsync(ParConceitoPadrao, ct)),
        LerBool(await ParametroAsync(ParDisponibilizarClienteFilial, ct)),
        LerBool(await ParametroAsync(ParUsaProjeto, ct)));

    // ── Leitura ──

    /// <summary>
    /// Os dados da aba Cliente. Sem cliente gravado: os padrões de um cliente novo (CL-01, CL-02). Com cliente sem a
    /// linha da filial logada mas com outras filiais: os campos da filial ficam travados, com o aviso (CL-D3).
    /// </summary>
    public async Task<ClienteDadosDto> ObterAsync(int idEntidade, CancellationToken ct = default)
    {
        var p = await LerParametrosAsync(ct);
        var cliente = idEntidade > 0
            ? await _context.Clientes.AsNoTracking().FirstOrDefaultAsync(c => c.IdCliente == idEntidade, ct)
            : null;
        if (cliente == null)
            return new ClienteDadosDto
            {
                Existe = false, Ativo = true, ItemFinanceiroPadrao = true, // CL-01
                IdClienteConceito = p.ConceitoPadrao,                     // CL-02
                ConceitoTravado = p.TravaConceito, UsaProjeto = p.UsaProjeto,
                Cartoes = [], Referencias = [], Bens = [], Parentes = [], Socios = [], Filiais = [],
                FiliaisUsuario = await FiliaisDoUsuarioAsync(ct), IdUsuarioLogado = _contexto.IdUsuario,
            };

        var filial = await _context.ClientesFilial.AsNoTracking()
            .FirstOrDefaultAsync(f => f.IdCliente == idEntidade && f.IdFilial == _contexto.IdFilial, ct);
        var temFiliais = filial != null || await _context.ClientesFilial.AnyAsync(f => f.IdCliente == idEntidade, ct);
        var empresa = await _context.ClientesEmpresa.AsNoTracking()
            .FirstOrDefaultAsync(e => e.IdCliente == idEntidade && e.IdEmpresa == _contexto.IdEmpresa, ct);

        return new ClienteDadosDto
        {
            Existe = true,
            IdCategoria = cliente.IdCategoria,
            IdClienteConceito = cliente.IdClienteConceito,
            CodigoAlternativo = cliente.CodigoAlternativo,
            InscricaoProdutor = cliente.InscricaoProdutor,
            Ativo = cliente.Ativo,
            IdAreaVenda = filial?.IdAreaVenda,
            IdRotaVenda = filial?.IdRotaVenda,
            IdRotaEntrega = filial?.IdRotaEntrega,
            IdProjetos = filial?.IdProjetos,
            IdComissionado = filial?.IdComissionado,
            IdCondicaoPagamento = empresa?.IdCondicaoPagamento,
            IdMeioPublicidade = empresa?.IdMeioPublicidade,
            IdTipoFrete = SemNaoInformado(cliente.IdTipoFrete),
            EnviarCNDNFe = cliente.EnviarCNDNFe,
            ObrigatorioReceberPedidoCompraB2B = cliente.ObrigatorioReceberPedidoCompraB2B,
            IdPortador = filial?.IdPortador,
            IdRotaCobranca = filial?.IdRotaCobranca,
            IdDiaSemanaCobranca = SemNaoInformado(cliente.IdDiaSemanaCobranca),
            HoraCobranca = cliente.HoraCobranca,
            ItemFinanceiroPadrao = cliente.ItemFinanceiroPadrao ?? false,
            IdImovel = SemNaoInformado(cliente.IdImovel),
            ValorAluguel = cliente.ValorAluguel,
            TipoOutraReceita = cliente.TipoOutraReceita,
            ValorOutraReceita = cliente.ValorOutraReceita,
            LocalTrabalho = cliente.LocalTrabalho,
            TelefoneTrabalho = cliente.TelefoneTrabalho,
            Profissao = cliente.Profissao,
            DataAdmissao = cliente.DataAdmissao,
            RendaMensal = cliente.RendaMensal,
            FilialEditavel = filial != null || !temFiliais,
            AvisoFilial = filial == null && temFiliais ? MsgFilialIndisponivel : null,
            ConceitoTravado = p.TravaConceito,
            UsaProjeto = p.UsaProjeto,
            IdUsuarioInclusao = cliente.IdUsuarioInclusao,
            DataInclusao = cliente.DataInclusao,
            HoraInclusao = cliente.HoraInclusao,
            IdUsuarioAlteracao = cliente.IdUsuarioAlteracao,
            DataAlteracao = cliente.DataAlteracao,
            HoraAlteracao = cliente.HoraAlteracao,
            // Parte 2 — as cinco listas, na ordem de gravação (id)
            Cartoes = (await _context.ClientesCartao.AsNoTracking().Where(c => c.IdCliente == idEntidade)
                .OrderBy(c => c.IdClienteCartao).ToListAsync(ct)).Select(ClienteListasRegras.ParaDto).ToList(),
            Referencias = (await _context.ClientesReferencia.AsNoTracking().Where(c => c.IdCliente == idEntidade)
                .OrderBy(c => c.IdClienteReferencia).ToListAsync(ct)).Select(ClienteListasRegras.ParaDto).ToList(),
            Bens = (await (from b in _context.ClientesBem.AsNoTracking()
                           join t in _context.TiposBem.AsNoTracking() on b.IdTipoBem equals t.IdTipoBem
                           where b.IdCliente == idEntidade
                           orderby b.IdClienteBem
                           select new { b, t.Descricao }).ToListAsync(ct))
                .Select(x => ClienteListasRegras.ParaDto(x.b) with { DescricaoTipoBem = x.Descricao }).ToList(),
            Parentes = (await _context.ClientesParente.AsNoTracking().Where(c => c.IdCliente == idEntidade)
                .OrderBy(c => c.IdClienteParente).ToListAsync(ct)).Select(ClienteListasRegras.ParaDto).ToList(),
            Socios = (await _context.ClientesSocio.AsNoTracking().Where(c => c.IdCliente == idEntidade)
                .OrderBy(c => c.IdClienteSocio).ToListAsync(ct)).Select(ClienteListasRegras.ParaDto).ToList(),
            // Parte 3 — aba Filial: a grade e as filiais do usuário logado (CL3-D2)
            Filiais = (await (from f in _context.ClientesFilial.AsNoTracking()
                              join e in _context.Entidades.AsNoTracking() on f.IdFilial equals e.IdEntidade into nomes
                              from e in nomes.DefaultIfEmpty()
                              where f.IdCliente == idEntidade
                              orderby f.IdFilial
                              select new { f.IdFilial, f.Ativo, Nome = e != null ? e.Nome : null }).ToListAsync(ct))
                .Select(x => new SalvarClienteFilialDto
                {
                    IdFilial = x.IdFilial, Ativo = x.Ativo, NomeFilial = x.Nome, Gravada = true,
                    Logada = x.IdFilial == _contexto.IdFilial,
                }).ToList(),
            FiliaisUsuario = await FiliaisDoUsuarioAsync(ct), IdUsuarioLogado = _contexto.IdUsuario,
        };
    }

    private static int? SemNaoInformado(int? codigo) => codigo is null or NaoInformado ? null : codigo;

    // ── Regras puras ──

    /// <summary>
    /// CL-06 (ClienteFilial.SetRotaVendaDefault / SetRotaCobrancaDefault): informar a rota de venda preenche a de
    /// entrega e a de cobrança vazias; informar a de cobrança preenche a de venda e a de entrega vazias. No legado roda no
    /// setter, só quando o campo muda.
    /// </summary>
    public static void AplicarRotasPadrao(ClienteFilial f, int? vendaAnterior, int? cobrancaAnterior)
    {
        if (f.IdRotaVenda is { } venda && venda != vendaAnterior)
        {
            f.IdRotaEntrega ??= venda;
            f.IdRotaCobranca ??= venda;
        }
        if (f.IdRotaCobranca is { } cobranca && cobranca != cobrancaAnterior)
        {
            f.IdRotaVenda ??= cobranca;
            f.IdRotaEntrega ??= cobranca;
        }
    }

    /// <summary>CL-01: o cliente novo com os padrões do construtor do legado.</summary>
    public static Cliente ClienteNovo(int idEntidade) => new()
    {
        IdCliente = idEntidade,
        Ativo = true,
        ItemFinanceiroPadrao = true,
        EnviarCNDNFe = false,
        ObrigatorioReceberPedidoCompraB2B = false,
        SituacaoSPC = SituacaoClienteSPC.Normal,
        Bloqueado = false,
        LimiteCredito = 0m,
        RendaMensal = 0m,
        ValorAluguel = 0m,
        ValorOutraReceita = 0m,
        IdImovel = NaoInformado,
        IdDiaSemanaCobranca = NaoInformado,
    };

    // ── Gravação ──

    /// <summary>
    /// Grava o papel Cliente com a Entidade (CL-D2), na transação dela. Papel desmarcado: exclui as linhas (CL-12).
    /// Papel marcado: inclui o cliente (CL-01, CL-02, CL-04) ou altera os campos que vieram; cria a linha da empresa
    /// logada e a da filial logada que faltarem (CL-D3). Devolve os erros; sem erros, salva.
    /// </summary>
    public virtual async Task<List<ValidationError>> SincronizarAsync(int idEntidade, bool marcado, SalvarClienteDto? dto,
        CancellationToken ct = default)
    {
        var erros = new List<ValidationError>();
        var cliente = await _context.Clientes.FirstOrDefaultAsync(c => c.IdCliente == idEntidade, ct);
        if (!marcado)
        {
            if (cliente != null)
            {
                // CL4-D5 (RV-61): com lançamento no SPC, o papel não sai (o legado falhava na FK do banco).
                if (await MotivoNaoExcluirAsync(idEntidade, ct) is { } motivo)
                {
                    erros.Add(new ValidationError("Cliente", motivo));
                    return erros;
                }
                await ExcluirAsync(idEntidade, ct);
            }
            return erros;
        }

        var p = await LerParametrosAsync(ct);
        var novo = cliente == null;
        var agora = DateTime.Now;
        if (novo)
        {
            cliente = ClienteNovo(idEntidade);
            cliente.IdClienteConceito = p.ConceitoPadrao; // CL-02
        }

        var filiais = await _context.ClientesFilial.Where(f => f.IdCliente == idEntidade).ToListAsync(ct);
        var filial = filiais.FirstOrDefault(f => f.IdFilial == _contexto.IdFilial);
        var filialNova = false;
        if (filial == null && filiais.Count == 0)
        {
            // CL-04 (cliente novo) e CL-D3 (cliente gravado sem nenhuma filial, gerado pela falha antiga).
            filial = FilialNova(idEntidade, _contexto.IdFilial, agora);
            filialNova = true;
        }

        var empresa = await _context.ClientesEmpresa
            .FirstOrDefaultAsync(e => e.IdCliente == idEntidade && e.IdEmpresa == _contexto.IdEmpresa, ct);
        var empresaNova = empresa == null;
        empresa ??= EmpresaNova(idEntidade, _contexto.IdEmpresa, agora);

        if (dto != null)
        {
            await AplicarClienteAsync(cliente!, dto, novo, p, erros, ct);
            if (filial != null)
                await AplicarFilialAsync(filial, dto, p, erros, ct);
            await AplicarEmpresaAsync(empresa, dto, erros, ct);
        }
        var listas = dto != null ? await PrepararListasAsync(idEntidade, dto, erros, ct) : null;
        // Parte 3: a grade só vale para um cliente já gravado (CL3-D4); no cliente novo a parte 1 cria as linhas.
        var gradeFiliais = !novo && dto?.Filiais != null ? await PrepararFiliaisAsync(dto.Filiais, filiais, erros, ct) : null;
        if (erros.Count > 0)
            return erros;

        if (novo)
        {
            cliente!.IdUsuarioInclusao = _contexto.IdUsuario; // CL-10
            cliente.DataInclusao = agora.Date;
            cliente.HoraInclusao = agora;
            _context.Clientes.Add(cliente);
        }
        else if (dto != null)
        {
            cliente!.IdUsuarioAlteracao = _contexto.IdUsuario; // CL-10
            cliente.DataAlteracao = agora.Date;
            cliente.HoraAlteracao = agora;
        }

        if (gradeFiliais != null)
            AplicarFiliais(idEntidade, gradeFiliais, filiais, filialNova ? filial : null, agora);
        if (filialNova)
            _context.ClientesFilial.Add(filial!);
        if (empresaNova)
            _context.ClientesEmpresa.Add(empresa);

        // CL-04 / PAR-19: só ao gravar o cliente pela primeira vez, uma linha para cada outra filial ativa da empresa.
        if (novo && p.DisponibilizarFilial)
        {
            var outras = await _context.Filiais.AsNoTracking()
                .Where(f => f.IdEmpresa == _contexto.IdEmpresa && f.IdFilial != _contexto.IdFilial && f.Ativo)
                .OrderBy(f => f.IdFilial).Select(f => f.IdFilial).ToListAsync(ct);
            foreach (var idFilial in outras)
                _context.ClientesFilial.Add(FilialNova(idEntidade, idFilial, agora));
        }

        if (listas != null)
            await GravarListasAsync(listas, ct);

        await _context.SaveChangesAsync(ct);
        return erros;
    }

    // ── Parte 2: as cinco listas (spec_entidade_cliente_parte2) ──

    /// <summary>Uma lista como vai ficar (null = não veio no corpo: não mexe — OP-CL2-05) e as linhas gravadas.</summary>
    private sealed record Lista<T>(List<T>? Nova, List<T> Gravados) where T : class;

    private sealed record Listas(Lista<ClienteCartao> Cartoes, Lista<ClienteReferencia> Referencias, Lista<ClienteBem> Bens,
        Lista<ClienteParente> Parentes, Lista<ClienteSocio> Socios);

    /// <summary>
    /// Monta as listas que vieram e confere as regras (VAL-CC/CR/CB/CP/CS). Linha com id que não é deste cliente conta como
    /// nova (como nos telefones da entidade).
    /// </summary>
    private async Task<Listas> PrepararListasAsync(int idCliente, SalvarClienteDto dto, List<ValidationError> erros, CancellationToken ct)
    {
        var hoje = DateTime.Today;

        var cartoes = await Montar(_context.ClientesCartao, idCliente, dto.Cartoes, c => c.IdClienteCartao, d => d.IdClienteCartao,
            (d, id) => d with { IdClienteCartao = id }, ClienteListasRegras.ParaEntidade, ct);
        if (cartoes.Nova != null) erros.AddRange(ClienteListasRegras.ValidarCartoes(cartoes.Nova));

        var referencias = await Montar(_context.ClientesReferencia, idCliente, dto.Referencias, c => c.IdClienteReferencia,
            d => d.IdClienteReferencia, (d, id) => d with { IdClienteReferencia = id }, ClienteListasRegras.ParaEntidade, ct);
        if (referencias.Nova != null) erros.AddRange(ClienteListasRegras.ValidarReferencias(referencias.Nova, hoje));

        var bens = await Montar(_context.ClientesBem, idCliente, dto.Bens, c => c.IdClienteBem, d => d.IdClienteBem,
            (d, id) => d with { IdClienteBem = id }, ClienteListasRegras.ParaEntidade, ct);
        if (bens.Nova != null)
        {
            erros.AddRange(ClienteListasRegras.ValidarBens(bens.Nova));
            var tipos = bens.Nova.Where(b => b.IdTipoBem > 0).Select(b => b.IdTipoBem).Distinct().ToList();
            var existentes = await _context.TiposBem.AsNoTracking().Where(t => tipos.Contains(t.IdTipoBem))
                .Select(t => t.IdTipoBem).ToListAsync(ct);
            if (tipos.Except(existentes).Any())
                erros.Add(new ValidationError("Bens.IdTipoBem", ClienteListasRegras.MsgTipoBemNaoEncontrado)); // VAL-CB-03
        }

        var parentes = await Montar(_context.ClientesParente, idCliente, dto.Parentes, c => c.IdClienteParente,
            d => d.IdClienteParente, (d, id) => d with { IdClienteParente = id }, ClienteListasRegras.ParaEntidade, ct);
        if (parentes.Nova != null) erros.AddRange(ClienteListasRegras.ValidarParentes(parentes.Nova, hoje));

        var socios = await Montar(_context.ClientesSocio, idCliente, dto.Socios, c => c.IdClienteSocio, d => d.IdClienteSocio,
            (d, id) => d with { IdClienteSocio = id }, ClienteListasRegras.ParaEntidade, ct);
        if (socios.Nova is { Count: > 0 })
        {
            // VAL-CS-03: PAR-03 (AceitaCnpjCpfInvalido), como o CPF do contato
            var aceita = LerBool(await ParametroAsync(EntidadeTelefoneContatoService.ParAceitaCnpjCpfInvalido, ct));
            erros.AddRange(ClienteListasRegras.ValidarSocios(socios.Nova, aceita, hoje));
        }

        return new Listas(cartoes, referencias, bens, parentes, socios);
    }

    private static async Task<Lista<T>> Montar<T, TDto>(DbSet<T> set, int idCliente, List<TDto>? dto, Func<T, int> id,
        Func<TDto, int?> idDto, Func<TDto, int?, TDto> semId, Func<int, TDto, T> converter, CancellationToken ct)
        where T : class
    {
        var gravados = await set.Where(e => EF.Property<int>(e, "IdCliente") == idCliente).ToListAsync(ct);
        if (dto == null) return new Lista<T>(null, gravados);
        var ids = gravados.Select(id).ToHashSet();
        var nova = dto.Select(d => converter(idCliente, idDto(d) is int i && ids.Contains(i) ? d : semId(d, null))).ToList();
        return new Lista<T>(nova, gravados);
    }

    /// <summary>OP-CL2-01: linha nova recebe o id do sequencial da classe; gravada atualiza; tirada da lista sai.</summary>
    private async Task GravarListasAsync(Listas l, CancellationToken ct)
    {
        await Gravar(_context.ClientesCartao, l.Cartoes, c => c.IdClienteCartao, (c, i) => c.IdClienteCartao = i, ClienteListasRegras.SeqCartao, ct);
        await Gravar(_context.ClientesReferencia, l.Referencias, c => c.IdClienteReferencia, (c, i) => c.IdClienteReferencia = i, ClienteListasRegras.SeqReferencia, ct);
        await Gravar(_context.ClientesBem, l.Bens, c => c.IdClienteBem, (c, i) => c.IdClienteBem = i, ClienteListasRegras.SeqBem, ct);
        await Gravar(_context.ClientesParente, l.Parentes, c => c.IdClienteParente, (c, i) => c.IdClienteParente = i, ClienteListasRegras.SeqParente, ct);
        await Gravar(_context.ClientesSocio, l.Socios, c => c.IdClienteSocio, (c, i) => c.IdClienteSocio = i, ClienteListasRegras.SeqSocio, ct);
    }

    private async Task Gravar<T>(DbSet<T> set, Lista<T> lista, Func<T, int> id, Action<T, int> setId, string sequencial,
        CancellationToken ct) where T : class
    {
        if (lista.Nova == null) return;
        var gravados = lista.Gravados.ToDictionary(id);
        foreach (var item in lista.Nova)
        {
            if (id(item) > 0 && gravados.Remove(id(item), out var g))
            {
                _context.Entry(g).CurrentValues.SetValues(item);
                continue;
            }
            setId(item, await _gerador.ProximoAsync(sequencial, SequencialTipo.Geral, ct));
            set.Add(item);
        }
        set.RemoveRange(gravados.Values);
    }

    // ── Parte 3: aba Filial (spec_entidade_cliente_parte3) ──

    private async Task<List<int>> FiliaisDoUsuarioAsync(CancellationToken ct) =>
        await _context.UsuariosFilial.AsNoTracking().Where(u => u.IdUsuario == _contexto.IdUsuario)
            .Select(u => u.IdFilial).Distinct().OrderBy(i => i).ToListAsync(ct);

    /// <summary>
    /// VAL-CF-01 e 04 (obrigatória, repetida, cadastrada); na exclusão, CL3-D1 (filial logada) e VAL-CF-03 (acesso do
    /// usuário). VAL-CF-02: a linha é a filial (PK); trocar a filial de uma linha gravada chega aqui como exclusão da
    /// antiga mais inclusão da nova, e a exclusão passa pelas mesmas regras. Devolve null quando há erro.
    /// </summary>
    private async Task<List<SalvarClienteFilialDto>?> PrepararFiliaisAsync(List<SalvarClienteFilialDto> dto,
        List<ClienteFilial> gravadas, List<ValidationError> erros, CancellationToken ct)
    {
        var regras = ClienteListasRegras.ValidarFiliais(dto);
        if (regras.Count > 0)
        {
            erros.AddRange(regras);
            return null;
        }
        var ids = dto.Select(d => d.IdFilial!.Value).ToHashSet();
        var gravadasIds = gravadas.Select(g => g.IdFilial).ToHashSet();
        var novas = ids.Where(i => !gravadasIds.Contains(i)).ToList();
        var existentes = await _context.Filiais.AsNoTracking().Where(f => novas.Contains(f.IdFilial))
            .Select(f => f.IdFilial).ToListAsync(ct);
        if (novas.Except(existentes).Any())
            erros.Add(new ValidationError("Filiais.IdFilial", ClienteListasRegras.MsgFilialNaoCadastrada));

        var removidas = gravadasIds.Where(i => !ids.Contains(i)).OrderBy(i => i).ToList();
        if (removidas.Count > 0)
        {
            var acesso = (await FiliaisDoUsuarioAsync(ct)).ToHashSet();
            foreach (var id in removidas)
            {
                if (id == _contexto.IdFilial)
                    erros.Add(new ValidationError("Filiais", ClienteListasRegras.MsgFilialLogada));          // CL3-D1
                else if (!acesso.Contains(id))
                    erros.Add(new ValidationError("Filiais",
                        string.Format(ClienteListasRegras.MsgFilialSemAcesso, _contexto.IdUsuario, id)));   // VAL-CF-03
            }
        }
        return erros.Count > 0 ? null : dto;
    }

    /// <summary>
    /// OP-CF-01..03: linha gravada só troca o Ativo; linha nova nasce como a da parte 1 (FilialNova), com o Ativo da
    /// grade; linha tirada sai. A linha logada criada agora pela parte 1 (<paramref name="criadaAgora"/>) só recebe o Ativo.
    /// </summary>
    private void AplicarFiliais(int idCliente, List<SalvarClienteFilialDto> dto, List<ClienteFilial> gravadas,
        ClienteFilial? criadaAgora, DateTime agora)
    {
        var porId = gravadas.ToDictionary(g => g.IdFilial);
        foreach (var d in dto)
        {
            var id = d.IdFilial!.Value;
            if (porId.Remove(id, out var g))
                g.Ativo = d.Ativo;
            else if (criadaAgora != null && criadaAgora.IdFilial == id)
                criadaAgora.Ativo = d.Ativo;
            else
            {
                var nova = FilialNova(idCliente, id, agora);
                nova.Ativo = d.Ativo;
                _context.ClientesFilial.Add(nova);
            }
        }
        _context.ClientesFilial.RemoveRange(porId.Values);
    }

    private ClienteFilial FilialNova(int idCliente, int idFilial, DateTime agora) => new()
    {
        IdCliente = idCliente,
        IdFilial = idFilial,
        Ativo = true,
        SaldoFinanciado = 0m,
        SaldoCheque = 0m,
        SaldoChequeDevolvido = 0m,
        IdOrigem = idCliente,                                   // ObjectGenerator: IdOrigemGerador
        IdProcessoOrigem = (int)ProcessoOrigem.ClienteFilial,   // IdProcessoOrigemGerador (1106)
        IdUsuarioInclusao = _contexto.IdUsuario,                // CL-10
        DataInclusao = agora.Date,
        HoraInclusao = agora,
    };

    private ClienteEmpresa EmpresaNova(int idCliente, int idEmpresa, DateTime agora) => new()
    {
        IdEmpresa = idEmpresa,
        IdCliente = idCliente,
        ValorLimiteCredito = 0m,
        Desconto = 0m,
        Juro = 0m,
        Multa = 0m,
        Bloqueia = false,
        Bloqueado = false,
        SaldoFinanciado = 0m,
        SaldoCheque = 0m,
        SaldoChequeDevolvido = 0m,
        IdUsuarioInclusao = _contexto.IdUsuario, // CL-10
        DataInclusao = agora.Date,
        HoraInclusao = agora,
    };

    private async Task AplicarClienteAsync(Cliente c, SalvarClienteDto dto, bool novo, Parametros p,
        List<ValidationError> erros, CancellationToken ct)
    {
        // CL-03 / CL-D6: com o PAR-04 ligado o conceito não muda — na inclusão fica o do PAR-10.
        var conceito = Id(dto.IdClienteConceito);
        if (p.TravaConceito)
        {
            if (!novo && conceito != c.IdClienteConceito)
                erros.Add(new ValidationError("Cliente.IdClienteConceito", MsgConceitoTravado));
        }
        else
        {
            if (conceito is { } idConceito && !await _context.ClientesConceito.AnyAsync(x => x.IdClienteConceito == idConceito, ct))
                erros.Add(NaoCadastrado("IdClienteConceito", "Conceito"));
            c.IdClienteConceito = conceito;
        }

        // CL-11: categoria analítica.
        var categoria = Id(dto.IdCategoria);
        if (categoria is { } idCategoria)
        {
            var tipo = await _context.Categorias.AsNoTracking().Where(x => x.IdCategoria == idCategoria)
                .Select(x => (int?)x.IdSinteticoAnalitico).FirstOrDefaultAsync(ct);
            if (tipo == null)
                erros.Add(NaoCadastrado("IdCategoria", "Categoria"));
            else if (tipo != Analitico)
                erros.Add(new ValidationError("Cliente.IdCategoria", MsgCategoriaSintetica));
        }
        c.IdCategoria = categoria;

        c.CodigoAlternativo = Texto(dto.CodigoAlternativo, "CodigoAlternativo", "Nº alternativo", 20, erros);
        c.InscricaoProdutor = Texto(dto.InscricaoProdutor, "InscricaoProdutor", "Inscrição produtor rural", 15, erros);
        c.Ativo = dto.Ativo;

        // CL-D4 / Regra 19: código do grupo certo; não informado como o banco grava (0 no Imóvel e no Dia, NULL no frete).
        c.IdTipoFrete = await EnumeradoAsync(dto.IdTipoFrete, GrupoTipoFrete, "IdTipoFrete", "tipo frete", erros, ct);
        c.IdDiaSemanaCobranca = await EnumeradoAsync(dto.IdDiaSemanaCobranca, GrupoDiaSemana, "IdDiaSemanaCobranca", "dia cobrança", erros, ct)
                                ?? NaoInformado;
        c.IdImovel = await EnumeradoAsync(dto.IdImovel, GrupoImovel, "IdImovel", "imóvel", erros, ct) ?? NaoInformado;

        c.EnviarCNDNFe = dto.EnviarCNDNFe;
        c.ObrigatorioReceberPedidoCompraB2B = dto.ObrigatorioReceberPedidoCompraB2B;
        c.HoraCobranca = dto.HoraCobranca;
        c.ItemFinanceiroPadrao = dto.ItemFinanceiroPadrao;
        // Campos double do legado: sem valor = 0.
        c.ValorAluguel = dto.ValorAluguel ?? 0m;
        c.TipoOutraReceita = Texto(dto.TipoOutraReceita, "TipoOutraReceita", "Descritivo de outras rendas", 30, erros);
        c.ValorOutraReceita = dto.ValorOutraReceita ?? 0m;
        c.LocalTrabalho = Texto(dto.LocalTrabalho, "LocalTrabalho", "Empresa de trabalho", 50, erros);
        c.TelefoneTrabalho = Texto(dto.TelefoneTrabalho, "TelefoneTrabalho", "Telefone de trabalho", 11, erros);
        c.Profissao = Texto(dto.Profissao, "Profissao", "Profissão", 30, erros);
        c.DataAdmissao = dto.DataAdmissao?.Date;
        c.RendaMensal = dto.RendaMensal ?? 0m;
    }

    private async Task AplicarFilialAsync(ClienteFilial f, SalvarClienteDto dto, Parametros p, List<ValidationError> erros,
        CancellationToken ct)
    {
        var idFilial = f.IdFilial;
        var vendaAnterior = f.IdRotaVenda;
        var cobrancaAnterior = f.IdRotaCobranca;

        f.IdRotaVenda = await RotaAsync(dto.IdRotaVenda, idFilial, "IdRotaVenda", "Rota de venda", erros, ct);
        f.IdRotaEntrega = await RotaAsync(dto.IdRotaEntrega, idFilial, "IdRotaEntrega", "Rota de entrega", erros, ct);
        f.IdRotaCobranca = await RotaAsync(dto.IdRotaCobranca, idFilial, "IdRotaCobranca", "Rota cobrança", erros, ct);
        AplicarRotasPadrao(f, vendaAnterior, cobrancaAnterior); // CL-06

        var area = Id(dto.IdAreaVenda);
        if (area is { } a && !await _context.AreasVenda.AnyAsync(x => x.IdAreaVenda == a && x.IdFilial == idFilial, ct))
            erros.Add(NaoCadastrado("IdAreaVenda", "Área de venda"));
        f.IdAreaVenda = area;

        var portador = Id(dto.IdPortador);
        if (portador is { } po && !await _context.Portadores.AnyAsync(x => x.IdPortador == po && x.IdFilial == idFilial, ct))
            erros.Add(NaoCadastrado("IdPortador", "Portador padrão"));
        f.IdPortador = portador;

        // CL-08 / PAR-58: sem o parâmetro o projeto não aparece e o gravado fica.
        if (p.UsaProjeto)
        {
            var projeto = Id(dto.IdProjetos);
            if (projeto is { } pr)
            {
                var tipo = await _projetos.TipoAsync(pr, idFilial, ct);
                if (tipo == null)
                    erros.Add(NaoCadastrado("IdProjetos", "Projeto"));
                else if (tipo != Analitico)
                    erros.Add(new ValidationError("Cliente.IdProjetos", MsgProjetoSintetico));
            }
            f.IdProjetos = projeto;
        }
        // Comissionado: só leitura até o papel Comissionado (CL-D8, PX-32).
    }

    private async Task AplicarEmpresaAsync(ClienteEmpresa e, SalvarClienteDto dto, List<ValidationError> erros, CancellationToken ct)
    {
        // CL-07: só condição de recebimento ou ambas.
        var condicao = Id(dto.IdCondicaoPagamento);
        if (condicao is { } idCondicao)
        {
            var disponibilidade = await _context.CondicoesPagamento.AsNoTracking()
                .Where(x => x.IdCondicaoPagamento == idCondicao).Select(x => new { x.IdDisponibilidade }).FirstOrDefaultAsync(ct);
            if (disponibilidade == null)
                erros.Add(NaoCadastrado("IdCondicaoPagamento", "Condição de pagamento preferencial"));
            else if (disponibilidade.IdDisponibilidade is not (Disponibilidade.Recebimento or Disponibilidade.Ambas))
                erros.Add(new ValidationError("Cliente.IdCondicaoPagamento", MsgCondicaoPagamento));
        }
        e.IdCondicaoPagamento = condicao;

        var meio = Id(dto.IdMeioPublicidade);
        if (meio is { } m && !await _context.MeiosPublicidade.AnyAsync(x => x.IdMeioPublicidade == m, ct))
            erros.Add(NaoCadastrado("IdMeioPublicidade", "Meio de publicidade"));
        e.IdMeioPublicidade = meio;
    }

    private async Task<int?> RotaAsync(int? id, int idFilial, string campo, string rotulo, List<ValidationError> erros,
        CancellationToken ct)
    {
        var rota = Id(id);
        if (rota is { } r && !await _context.Rotas.AnyAsync(x => x.IdRota == r && x.IdFilial == idFilial, ct))
            erros.Add(NaoCadastrado(campo, rotulo));
        return rota;
    }

    /// <summary>CL-D4 (Regra 19): o código precisa ser do grupo; null ou 0 = não informado (null).</summary>
    private async Task<int?> EnumeradoAsync(int? codigo, int grupo, string campo, string rotulo, List<ValidationError> erros,
        CancellationToken ct)
    {
        if (codigo is null or NaoInformado)
            return null;
        var valido = await _context.TiposEnumerados.AnyAsync(t => t.IdTipoEnumerado == codigo && t.IdTipoEnumeradoPai == grupo, ct);
        if (!valido)
        {
            // Mesma mensagem dos enumerados dos Dados gerais (EntidadeDadosGerais.Codigo, VAL-DG-04).
            erros.Add(new ValidationError("Cliente." + campo, $"Código de {rotulo} inválido: {codigo}."));
            return null;
        }
        return codigo;
    }

    private static int? Id(int? id) => id is > 0 ? id : null;

    private static ValidationError NaoCadastrado(string campo, string rotulo) =>
        new("Cliente." + campo, CadastroRegras.MsgNaoCadastrado(rotulo));

    private static string? Texto(string? valor, string campo, string rotulo, int tamanho, List<ValidationError> erros)
    {
        var v = CadastroRegras.Opcional(valor); // texto vazio vira null, como o binder do legado
        if (CadastroRegras.Tamanho("Cliente." + campo, rotulo, v, tamanho) is { } erro)
            erros.Add(erro);
        return v;
    }

    // ── Exclusão ──

    /// <summary>CL-12 (Cliente.ExecutarExcluir): exclui antes as linhas de filial e de empresa, de todas as filiais e empresas.</summary>
    /// <summary>Busca do tipo `cliente` do Lookup (ClienteService.LookupAsync).</summary>
    public async Task<IReadOnlyList<CadastroLookupDto>> LookupAsync(string? texto, CancellationToken ct = default)
    {
        var q = from c in _context.Clientes.AsNoTracking()
                join e in _context.Entidades.AsNoTracking() on c.IdCliente equals e.IdEntidade
                select new { c.IdCliente, e.Nome, Ativo = c.Ativo && e.Ativo };
        var t = texto?.Trim() ?? string.Empty;
        if (t.Length == 0)
            q = q.Where(x => x.Ativo);
        else if (int.TryParse(t, out var id))
            q = q.Where(x => x.IdCliente == id || (x.Ativo && x.Nome.Contains(t)));
        else
            q = q.Where(x => x.Ativo && x.Nome.Contains(t));
        var lista = await q.OrderBy(x => x.Nome).Take(50).ToListAsync(ct);
        return lista.Select(x => new CadastroLookupDto(x.IdCliente.ToString(), x.Nome)).ToList();
    }

    /// <summary>CL4-D5 (RV-61): o motivo de não excluir o cliente (lançamentos no SPC), ou null.</summary>
    public Task<string?> MotivoNaoExcluirAsync(int idEntidade, CancellationToken ct = default) =>
        ClienteSpcService.MotivoNaoExcluirAsync(_context, idEntidade, ct);

    public async Task ExcluirAsync(int idEntidade, CancellationToken ct = default)
    {
        // OP-CL2-03: as cinco listas saem antes do cliente (FKs para GLOCLIENTE)
        _context.ClientesCartao.RemoveRange(await _context.ClientesCartao.Where(c => c.IdCliente == idEntidade).ToListAsync(ct));
        _context.ClientesReferencia.RemoveRange(await _context.ClientesReferencia.Where(c => c.IdCliente == idEntidade).ToListAsync(ct));
        _context.ClientesBem.RemoveRange(await _context.ClientesBem.Where(c => c.IdCliente == idEntidade).ToListAsync(ct));
        _context.ClientesParente.RemoveRange(await _context.ClientesParente.Where(c => c.IdCliente == idEntidade).ToListAsync(ct));
        _context.ClientesSocio.RemoveRange(await _context.ClientesSocio.Where(c => c.IdCliente == idEntidade).ToListAsync(ct));
        _context.ClientesFilial.RemoveRange(await _context.ClientesFilial.Where(f => f.IdCliente == idEntidade).ToListAsync(ct));
        _context.ClientesEmpresa.RemoveRange(await _context.ClientesEmpresa.Where(e => e.IdCliente == idEntidade).ToListAsync(ct));
        await _context.SaveChangesAsync(ct);
        var cliente = await _context.Clientes.FirstOrDefaultAsync(c => c.IdCliente == idEntidade, ct);
        if (cliente != null)
        {
            _context.Clientes.Remove(cliente);
            await _context.SaveChangesAsync(ct);
        }
    }
}
