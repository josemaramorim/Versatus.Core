using Microsoft.EntityFrameworkCore;
using Versatus.AcessoGlobal.Domain.DTOs;
using Versatus.AcessoGlobal.Domain.Entities;
using Versatus.AcessoGlobal.Infrastructure;
using Versatus.Framework.Context;
using Versatus.Framework.Sequences;
using Versatus.Framework.Validation;

namespace Versatus.AcessoGlobal.Domain.Services;

/// <summary>
/// Papel Fornecedor da Entidade — docs/spec_entidade_fornecedor_parte1.md v1.0. Legado: Fornecedor.cs,
/// FornecedorRepresentante.cs, FornecedorConta.cs e a aba Fornecedor do FEntidade.cs. Usa o contexto de escrita (a mesma
/// transação da Entidade).
/// </summary>
public class EntidadeFornecedorService
{
    /// <summary>VAL-FN-01: a mesma mensagem do cliente.</summary>
    public const string MsgCategoriaSintetica = EntidadeClienteService.MsgCategoriaSintetica;
    /// <summary>VAL-FN-02 (FornecedorRepresentante.cs l. 57).</summary>
    public const string MsgRepresentanteIgualEntidade = "O representante informado deve ser diferente do cadastro da entidade ({0}) selecionada.";
    /// <summary>VAL-FN-03 (l. 66).</summary>
    public const string MsgRepresentanteRepetido = "Este representante já foi informado.";
    /// <summary>FN-D4: mensagens novas (no legado, erro de banco).</summary>
    public const string MsgBanco = "Deve ser informado o banco.";
    public const string MsgAgencia = "Deve ser informada a agência.";
    public const string MsgDigitoAgencia = "Deve ser informado o dígito da agência.";
    public const string MsgConta = "Deve ser informada a conta.";
    public const string MsgDigitoConta = "Deve ser informado o dígito da conta.";

    public const string SeqConta = "FornecedorConta";
    /// <summary>VAL-FN-05: tamanho do FAVORECIDO.</summary>
    public const int TamanhoFavorecido = 50;

    private const int Analitico = 34;

    private readonly AcessoGlobalDbContext _context;
    private readonly IContextoExecucao _contexto;
    private readonly IGeradorSequencial _gerador;

    public EntidadeFornecedorService(AcessoGlobalDbContext context, IContextoExecucao contexto, IGeradorSequencial gerador)
    {
        _context = context;
        _contexto = contexto;
        _gerador = gerador;
    }

    protected virtual DateTime Agora() => DateTime.Now;

    /// <summary>
    /// Grava o papel com a Entidade (FN-D2). Desmarcado: exclui o fornecedor com as listas (OP-FN-03). Marcado: inclui
    /// (OP-FN-01) ou altera (OP-FN-02); as listas que não vieram ficam como estão. Sem erros, salva.
    /// </summary>
    public virtual async Task<List<ValidationError>> SincronizarAsync(int idEntidade, bool marcado, SalvarFornecedorDto? dto,
        CancellationToken ct = default)
    {
        var erros = new List<ValidationError>();
        var fornecedor = await _context.Fornecedores.FirstOrDefaultAsync(f => f.IdFornecedor == idEntidade, ct);
        if (!marcado)
        {
            if (fornecedor != null)
                await ExcluirAsync(idEntidade, ct);
            return erros;
        }

        var novo = fornecedor == null;
        if (!novo && dto == null)
            return erros; // FN-D2: bloco ausente não mexe no gravado

        if (dto != null)
        {
            await ValidarCamposAsync(dto, erros, ct);
            if (dto.Representantes != null)
                await ValidarRepresentantesAsync(idEntidade, dto.Representantes, erros, ct);
            if (dto.Contas != null)
                await ValidarContasAsync(dto.Contas, erros, ct);
        }
        if (erros.Count > 0)
            return erros;

        var agora = Agora();
        if (novo)
        {
            fornecedor = new Fornecedor
            {
                IdFornecedor = idEntidade,
                Ativo = true,
                IsFornecedorCotacao = true, // OP-FN-01: padrão do construtor do legado
                IdUsuarioInclusao = _contexto.IdUsuario,
                DataInclusao = agora.Date,
                HoraInclusao = agora,
            };
            _context.Fornecedores.Add(fornecedor);
        }
        else
        {
            fornecedor!.IdUsuarioAlteracao = _contexto.IdUsuario;
            fornecedor.DataAlteracao = agora.Date;
            fornecedor.HoraAlteracao = agora;
        }
        if (dto != null)
        {
            fornecedor.IdCategoria = dto.IdCategoria is > 0 ? dto.IdCategoria : null;
            fornecedor.IdCondicaoPagamento = dto.IdCondicaoPagamento is > 0 ? dto.IdCondicaoPagamento : null;
            fornecedor.CodigoAlternativo = string.IsNullOrWhiteSpace(dto.CodigoAlternativo) ? null : dto.CodigoAlternativo.Trim();
            fornecedor.IsFornecedorCotacao = dto.FornecedorCotacao;
            fornecedor.Ativo = dto.Ativo;
        }
        await _context.SaveChangesAsync(ct);

        if (dto?.Representantes != null)
            await GravarRepresentantesAsync(idEntidade, dto.Representantes, ct);
        if (dto?.Contas != null)
            await GravarContasAsync(idEntidade, dto.Contas, ct);
        await _context.SaveChangesAsync(ct);
        return erros;
    }

    private async Task ValidarCamposAsync(SalvarFornecedorDto dto, List<ValidationError> erros, CancellationToken ct)
    {
        if (dto.IdCategoria is int idCategoria and > 0)
        {
            var tipo = await _context.Categorias.AsNoTracking().Where(c => c.IdCategoria == idCategoria)
                .Select(c => (int?)c.IdSinteticoAnalitico).FirstOrDefaultAsync(ct);
            if (tipo == null)
                erros.Add(new ValidationError("Fornecedor.IdCategoria", CadastroRegras.MsgNaoCadastrado("Categoria")));
            else if (tipo != Analitico)
                erros.Add(new ValidationError("Fornecedor.IdCategoria", MsgCategoriaSintetica)); // VAL-FN-01
        }
        if (dto.IdCondicaoPagamento is int idCondicao and > 0 &&
            !await _context.CondicoesPagamento.AsNoTracking().AnyAsync(c => c.IdCondicaoPagamento == idCondicao, ct))
            erros.Add(new ValidationError("Fornecedor.IdCondicaoPagamento", CadastroRegras.MsgNaoCadastrado("Condição de pagamento")));
    }

    /// <summary>
    /// VAL-FN-02 e 03, e o representante cadastrado (FN-D3). VAL-FN-04 (não trocar o representante de uma linha
    /// gravada) fica no diálogo: a linha é a chave, e a troca chega aqui como exclusão mais inclusão.
    /// </summary>
    private async Task ValidarRepresentantesAsync(int idEntidade, List<int> ids, List<ValidationError> erros, CancellationToken ct)
    {
        if (ids.Contains(idEntidade))
            erros.Add(new ValidationError("Fornecedor.Representantes", string.Format(MsgRepresentanteIgualEntidade, idEntidade)));
        if (ids.Count != ids.Distinct().Count())
            erros.Add(new ValidationError("Fornecedor.Representantes", MsgRepresentanteRepetido));
        var distintos = ids.Distinct().ToList();
        var cadastrados = await _context.Representantes.AsNoTracking().Where(r => distintos.Contains(r.IdRepresentante))
            .Select(r => r.IdRepresentante).ToListAsync(ct);
        if (distintos.Except(cadastrados).Any())
            erros.Add(new ValidationError("Fornecedor.Representantes", CadastroRegras.MsgNaoCadastrado("Representante")));
    }

    /// <summary>FN-D4: banco, agência, dígito da agência, conta e dígito da conta obrigatórios; banco cadastrado.</summary>
    private async Task ValidarContasAsync(List<SalvarFornecedorContaDto> contas, List<ValidationError> erros, CancellationToken ct)
    {
        void Exigir(bool falta, string campo, string msg)
        {
            if (falta && !erros.Any(e => e.Campo == campo))
                erros.Add(new ValidationError(campo, msg));
        }
        foreach (var c in contas)
        {
            Exigir(c.IdBanco <= 0, "Fornecedor.Contas.IdBanco", MsgBanco);
            Exigir(string.IsNullOrWhiteSpace(c.Agencia), "Fornecedor.Contas.Agencia", MsgAgencia);
            Exigir(string.IsNullOrWhiteSpace(c.DigitoAgencia), "Fornecedor.Contas.DigitoAgencia", MsgDigitoAgencia);
            Exigir(string.IsNullOrWhiteSpace(c.ContaCorrente), "Fornecedor.Contas.ContaCorrente", MsgConta);
            Exigir(string.IsNullOrWhiteSpace(c.DigitoConta), "Fornecedor.Contas.DigitoConta", MsgDigitoConta);
        }
        var bancos = contas.Where(c => c.IdBanco > 0).Select(c => c.IdBanco).Distinct().ToList();
        var existentes = await _context.Bancos.AsNoTracking().Where(b => bancos.Contains(b.IdBanco)).Select(b => b.IdBanco).ToListAsync(ct);
        if (bancos.Except(existentes).Any())
            erros.Add(new ValidationError("Fornecedor.Contas.IdBanco", CadastroRegras.MsgNaoCadastrado("Banco")));
    }

    private async Task GravarRepresentantesAsync(int idFornecedor, List<int> ids, CancellationToken ct)
    {
        var gravados = await _context.FornecedoresRepresentante.Where(f => f.IdFornecedor == idFornecedor).ToListAsync(ct);
        var novos = ids.Distinct().ToHashSet();
        _context.FornecedoresRepresentante.RemoveRange(gravados.Where(g => !novos.Contains(g.IdRepresentante)));
        foreach (var id in novos.Where(i => gravados.All(g => g.IdRepresentante != i)))
            _context.FornecedoresRepresentante.Add(new FornecedorRepresentante { IdFornecedor = idFornecedor, IdRepresentante = id });
    }

    /// <summary>Linha nova recebe o id do sequencial; gravada atualiza; tirada da lista sai. VAL-FN-05 corta o favorecido.</summary>
    private async Task GravarContasAsync(int idFornecedor, List<SalvarFornecedorContaDto> contas, CancellationToken ct)
    {
        var gravados = (await _context.FornecedoresConta.Where(c => c.IdFornecedor == idFornecedor).ToListAsync(ct))
            .ToDictionary(c => c.IdFornecedorConta);
        foreach (var d in contas)
        {
            var conta = d.IdFornecedorConta is int id && gravados.Remove(id, out var g) ? g : null;
            if (conta == null)
            {
                conta = new FornecedorConta
                {
                    IdFornecedorConta = await _gerador.ProximoAsync(SeqConta, SequencialTipo.Geral, ct),
                    IdFornecedor = idFornecedor,
                };
                _context.FornecedoresConta.Add(conta);
            }
            conta.IdBanco = d.IdBanco;
            conta.Agencia = d.Agencia!.Trim();
            conta.DigitoAgencia = d.DigitoAgencia!.Trim();
            conta.ContaCorrente = d.ContaCorrente!.Trim();
            conta.DigitoConta = d.DigitoConta!.Trim();
            conta.TipoConta = Vazio(d.TipoConta);
            conta.Favorecido = Cortar(Vazio(d.Favorecido), TamanhoFavorecido);
            conta.CpfCnpjFavorecido = Vazio(d.CpfCnpjFavorecido);
            conta.Complemento = Vazio(d.Complemento);
        }
        _context.FornecedoresConta.RemoveRange(gravados.Values);
    }

    private static string? Vazio(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();

    public static string? Cortar(string? s, int tamanho) => s != null && s.Length > tamanho ? s[..tamanho] : s;

    /// <summary>Dados da aba (FN-D2); sem fornecedor gravado, os padrões de um novo.</summary>
    public async Task<FornecedorDadosDto> ObterAsync(int idEntidade, CancellationToken ct = default)
    {
        var f = await _context.Fornecedores.AsNoTracking().FirstOrDefaultAsync(x => x.IdFornecedor == idEntidade, ct);
        if (f == null)
            return new FornecedorDadosDto();

        var representantes = await (from r in _context.FornecedoresRepresentante.AsNoTracking()
                                    join e in _context.Entidades.AsNoTracking() on r.IdRepresentante equals e.IdEntidade
                                    where r.IdFornecedor == idEntidade
                                    orderby e.Nome
                                    select new FornecedorRepresentanteDadosDto(r.IdRepresentante, e.Nome)).ToListAsync(ct);
        var contas = await (from c in _context.FornecedoresConta.AsNoTracking()
                            join b in _context.Bancos.AsNoTracking() on c.IdBanco equals b.IdBanco
                            where c.IdFornecedor == idEntidade
                            orderby c.IdFornecedorConta
                            select new FornecedorContaDadosDto
                            {
                                IdFornecedorConta = c.IdFornecedorConta,
                                IdBanco = c.IdBanco,
                                DescricaoBanco = b.Descricao,
                                Agencia = c.Agencia,
                                DigitoAgencia = c.DigitoAgencia,
                                ContaCorrente = c.ContaCorrente,
                                DigitoConta = c.DigitoConta,
                                TipoConta = c.TipoConta,
                                Favorecido = c.Favorecido,
                                CpfCnpjFavorecido = c.CpfCnpjFavorecido,
                                Complemento = c.Complemento,
                            }).ToListAsync(ct);
        return new FornecedorDadosDto
        {
            Existe = true,
            IdCategoria = f.IdCategoria,
            IdCondicaoPagamento = f.IdCondicaoPagamento,
            CodigoAlternativo = f.CodigoAlternativo,
            FornecedorCotacao = f.IsFornecedorCotacao,
            Ativo = f.Ativo,
            Representantes = representantes,
            Contas = contas,
            UsuarioInclusao = await UsuarioAsync(f.IdUsuarioInclusao, ct),
            DataInclusao = f.DataInclusao,
            HoraInclusao = f.HoraInclusao,
            UsuarioAlteracao = await UsuarioAsync(f.IdUsuarioAlteracao, ct),
            DataAlteracao = f.DataAlteracao,
            HoraAlteracao = f.HoraAlteracao,
        };
    }

    private async Task<string?> UsuarioAsync(int? id, CancellationToken ct)
    {
        if (id is not int i)
            return null;
        // Projeção só de id e nome (RV-25: o banco atual não tem GLOUSUARIO.TemaModo).
        var nome = await _context.Usuarios.AsNoTracking().Where(u => u.IdUsuario == i).Select(u => u.Nome).FirstOrDefaultAsync(ct);
        return nome == null ? i.ToString() : $"{i} - {nome}";
    }

    /// <summary>Busca do tipo `banco` do Lookup (FN-D5, exceção PX-12): só ativos; código exato acha também inativo.</summary>
    public async Task<IReadOnlyList<CadastroLookupDto>> LookupBancosAsync(string? texto, CancellationToken ct = default)
    {
        var q = _context.Bancos.AsNoTracking();
        var t = texto?.Trim() ?? string.Empty;
        if (t.Length == 0)
            q = q.Where(b => b.Ativo);
        else if (int.TryParse(t, out var id))
            q = q.Where(b => b.IdBanco == id || (b.Ativo && b.Descricao.Contains(t)));
        else
            q = q.Where(b => b.Ativo && b.Descricao.Contains(t));
        var lista = await q.OrderBy(b => b.Descricao).Select(b => new { b.IdBanco, b.Descricao }).Take(50).ToListAsync(ct);
        return lista.Select(b => new CadastroLookupDto(b.IdBanco.ToString(), b.Descricao)).ToList();
    }

    /// <summary>OP-FN-03 e exclusão da Entidade: as contas, os representantes e o fornecedor.</summary>
    public async Task ExcluirAsync(int idEntidade, CancellationToken ct = default)
    {
        var f = await _context.Fornecedores.FirstOrDefaultAsync(x => x.IdFornecedor == idEntidade, ct);
        if (f == null)
            return;
        _context.FornecedoresConta.RemoveRange(await _context.FornecedoresConta.Where(c => c.IdFornecedor == idEntidade).ToListAsync(ct));
        _context.FornecedoresRepresentante.RemoveRange(
            await _context.FornecedoresRepresentante.Where(r => r.IdFornecedor == idEntidade).ToListAsync(ct));
        await _context.SaveChangesAsync(ct);
        _context.Fornecedores.Remove(f);
        await _context.SaveChangesAsync(ct);
    }
}
