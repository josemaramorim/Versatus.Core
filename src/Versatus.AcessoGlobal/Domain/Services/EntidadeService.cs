using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Versatus.Framework.Context;
using Versatus.Framework.Sequences;
using Versatus.AcessoGlobal.Domain.Entities;
using Versatus.AcessoGlobal.Domain.Repositories;
using Versatus.AcessoGlobal.Domain.DTOs;
using Versatus.AcessoGlobal.Domain.Location;
using Versatus.AcessoGlobal.Infrastructure;
using Versatus.Framework.Pagination;
using Versatus.Framework.Validation;

namespace Versatus.AcessoGlobal.Domain.Services;

public class EntidadeService : IEntidadeService
{
    private readonly IEntidadeRepository _repository;
    private readonly IParametroRepository _parametroRepository;
    private readonly IGeradorSequencial _geradorSequencial;
    private readonly IContextoExecucao _contexto;
    private readonly ILogger<EntidadeService> _logger;
    private readonly AcessoGlobalDbContext _context;
    private readonly IServiceProvider _serviceProvider;

    public EntidadeService(
        IEntidadeRepository repository,
        IParametroRepository parametroRepository,
        IGeradorSequencial geradorSequencial,
        IContextoExecucao contexto,
        ILogger<EntidadeService> logger,
        AcessoGlobalDbContext context,
        IServiceProvider serviceProvider)
    {
        _repository = repository;
        _parametroRepository = parametroRepository;
        _geradorSequencial = geradorSequencial;
        _contexto = contexto;
        _logger = logger;
        _context = context;
        _serviceProvider = serviceProvider;
    }

    public async Task<IEnumerable<Entidade>> ListarUltimasAsync(int limite = 50, CancellationToken cancellationToken = default)
    {
        return await _repository.ListarEntidadesAsync(limite);
    }

    public async Task<Entidade?> ObterPorIdAsync(int id, CancellationToken cancellationToken = default)
    {
        return await _repository.GetByIdAsync(id, cancellationToken);
    }

    public async Task<Entidade> CriarAsync(CriarEntidadeDto dto, CancellationToken cancellationToken = default)
    {
        var tipoEnum = dto.TipoPessoa.ToUpper() == "J" || dto.TipoPessoa.ToUpper() == "JURIDICA"
            ? EntidadeTipoPessoa.Juridica
            : EntidadeTipoPessoa.Fisica;

        var entidade = new Entidade
        {
            Nome = dto.Nome,
            TipoPessoa = tipoEnum
        };

        if (tipoEnum == EntidadeTipoPessoa.Fisica)
        {
            entidade.PessoaFisica = new DadosPessoaFisica
            {
                Cpf = dto.Cpf ?? string.Empty
            };
        }
        else
        {
            entidade.PessoaJuridica = new DadosPessoaJuridica
            {
                Cnpj = dto.Cnpj ?? string.Empty,
                RazaoSocial = dto.RazaoSocial ?? dto.Nome
            };
        }

        return await CriarAsync(entidade, cancellationToken);
    }

    public async Task<Entidade> CriarAsync(Entidade entidade, CancellationToken cancellationToken = default)
    {
        // 1. Validações completas
        var validation = await ValidarEntidadeAsync(entidade, isNew: true, cancellationToken);
        if (!validation.IsValid)
        {
            throw new InvalidOperationException(validation.Errors[0].Mensagem);
        }

        // 2. Geração de Sequencial (Padrão legado: Tabela "Entidade")
        entidade.IdEntidade = await _geradorSequencial.ProximoAsync("Entidade", SequencialTipo.Geral, cancellationToken);

        // 3. Auditoria Inclusão
        entidade.IdUsuarioInclusao = _contexto.IdUsuario;
        entidade.DataInclusao = DateTime.Today;
        entidade.HoraInclusao = DateTime.Now;

        // 4. Salvar
        await _repository.AddAsync(entidade, cancellationToken);
        await _repository.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("Entidade {IdEntidade} ({Nome}) criada com sucesso.", entidade.IdEntidade, entidade.Nome);

        return entidade;
    }

    public async Task AtualizarAsync(Entidade entidade, CancellationToken cancellationToken = default)
    {
        // 1. Validações completas
        var validation = await ValidarEntidadeAsync(entidade, isNew: false, cancellationToken);
        if (!validation.IsValid)
        {
            throw new InvalidOperationException(validation.Errors[0].Mensagem);
        }

        // 2. Auditoria Alteração
        entidade.IdUsuarioAlteracao = _contexto.IdUsuario;
        entidade.DataAlteracao = DateTime.Today;
        entidade.HoraAlteracao = DateTime.Now;

        // 3. Atualizar
        await _repository.UpdateAsync(entidade, cancellationToken);
        await _repository.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("Entidade {IdEntidade} atualizada com sucesso.", entidade.IdEntidade);
    }

    private async Task<ValidationResult> ValidarEntidadeAsync(Entidade entidade, bool isNew, CancellationToken cancellationToken, string? cpfCnpjAnterior = null)
    {
        var errors = new List<ValidationError>();

        // 0. Validações Legadas e Obrigatórias
        var temPapel = 
            entidade.IsCliente || entidade.IsFornecedor || entidade.IsTransportadora || entidade.IsComissionado ||
            entidade.IsAgenciaBancaria || entidade.IsInstituicaoFinanceira || entidade.IsFilial || entidade.IsFuncionario ||
            entidade.IsObra || entidade.IsRepresentante || entidade.IsOutro || entidade.IsProspecto ||
            entidade.IsContador || entidade.IsAluno || entidade.IsProfessor || entidade.IsIntermediadorComercial;

        if (!temPapel)
        {
            errors.Add(new ValidationError("IsCliente", "Pelo menos um tipo de entidade (papel) deve ser selecionado."));
        }

        if (entidade.IsFilial)
        {
            if (entidade.TipoPessoa == EntidadeTipoPessoa.Fisica && (entidade.PessoaFisica == null || entidade.PessoaFisica.FisicaTipoJuridica != true))
            {
                errors.Add(new ValidationError("FisicaTipoJuridica", "Para entidade do tipo 'Filial' definida como pessoa 'Física', deve estar marcado 'Pessoa física com característica de jurídica'."));
            }
        }

        if (entidade.IsFuncionario)
        {
            if (entidade.TipoPessoa == EntidadeTipoPessoa.Juridica || (entidade.PessoaFisica != null && entidade.PessoaFisica.FisicaTipoJuridica == true))
            {
                errors.Add(new ValidationError("IsFuncionario", "Para a entidade do tipo 'Funcionário', deve ser pessoa física e não possuir característica de pessoa jurídica."));
            }
        }

        if (entidade.IsIntermediadorComercial)
        {
            if (entidade.TipoPessoa == EntidadeTipoPessoa.Fisica)
            {
                errors.Add(new ValidationError("TipoPessoa", "Para a entidade do tipo 'Intermediador', deve ser SOMENTE pessoa definida como jurídica."));
            }

            if (entidade.PessoaJuridica == null || string.IsNullOrWhiteSpace(entidade.PessoaJuridica.Cnpj))
            {
                errors.Add(new ValidationError("Cnpj", "Para a entidade do tipo 'Intermediador', deve ser informado o CNPJ."));
            }

            var idFilialLogada = _contexto.IdFilial;
            var filial = await _repository.GetByIdAsync(idFilialLogada, cancellationToken);
            if (filial != null && filial.PessoaJuridica != null && !string.IsNullOrEmpty(filial.PessoaJuridica.Cnpj) &&
                entidade.PessoaJuridica != null && !string.IsNullOrEmpty(entidade.PessoaJuridica.Cnpj))
            {
                var cleanCnpjFilial = new string(filial.PessoaJuridica.Cnpj.Where(char.IsDigit).ToArray());
                var cleanCnpjEntidade = new string(entidade.PessoaJuridica.Cnpj.Where(char.IsDigit).ToArray());
                if (cleanCnpjFilial.Equals(cleanCnpjEntidade))
                {
                    errors.Add(new ValidationError("Cnpj", "Para a entidade do tipo 'Intermediador', deve ser informado CNPJ DIFERENTE do CNPJ da filial logada."));
                }
            }
        }

        // Entidade.ValidarInscricaoEstadual com o PAR-51 (spec_entidade_dados_gerais VAL-DG-06).
        EntidadeDadosGerais.ValidarInscricaoEstadual(entidade, await _parametroRepository.GetParametroValorAsync(
            EntidadeDadosGerais.ParTipoValidacaoInscricaoEstadual, _contexto.IdEmpresa, _contexto.IdFilial, cancellationToken), errors);
        EntidadeDadosGerais.ValidarEmails(entidade, errors); // VAL-DG-07

        // VAL-TE-03: obrigatoriedade do tipo específico (PAR-52; cliente ativo PAR-53; fornecedor ativo PAR-54).
        if (entidade.IdTipoEspecificoEntidade is null)
        {
            var p52 = await ParametroDaEmpresaAsync(EntidadeTipoEspecifico.ParValidacao, cancellationToken);
            var p53 = await ParametroDaEmpresaAsync(EntidadeTipoEspecifico.ParValidacaoCliente, cancellationToken);
            var p54 = await ParametroDaEmpresaAsync(EntidadeTipoEspecifico.ParValidacaoFornecedor, cancellationToken);
            // O papel ativo só é lido quando o parâmetro dele muda o resultado (papel novo nasce ativo).
            var indice = EntidadeTipoEspecifico.Indice(p52);
            var clienteAtivo = entidade.IsCliente && indice < 2 && EntidadeTipoEspecifico.Indice(p53) != indice &&
                ((await _serviceProvider.GetRequiredService<IClienteRepository>()
                    .GetByIdAsync(entidade.IdEntidade, cancellationToken))?.Ativo ?? true);
            if (clienteAtivo) indice = EntidadeTipoEspecifico.Indice(p53);
            var fornecedorAtivo = entidade.IsFornecedor && indice < 2 && EntidadeTipoEspecifico.Indice(p54) != indice &&
                ((await _serviceProvider.GetRequiredService<IFornecedorRepository>()
                    .GetByIdAsync(entidade.IdEntidade, cancellationToken))?.Ativo ?? true);
            entidade.AvisoTipoEspecifico = EntidadeTipoEspecifico.ValidarObrigatoriedade(null, p52, clienteAtivo, p53,
                fornecedorAtivo, p54, errors);
        }

        if (!string.IsNullOrWhiteSpace(entidade.InscricaoSuframa))
        {
            var cleanSuframa = new string(entidade.InscricaoSuframa.Where(char.IsDigit).ToArray());
            if (string.IsNullOrEmpty(cleanSuframa))
            {
                errors.Add(new ValidationError("InscricaoSuframa", "Deve ser informado para inscrição SUFRAMA somente caracteres numéricos."));
            }
            if (cleanSuframa.Length != 9)
            {
                errors.Add(new ValidationError("InscricaoSuframa", "Deve ser informado 9 caracteres numéricos para inscrição SUFRAMA."));
            }
            if (cleanSuframa.StartsWith("00"))
            {
                errors.Add(new ValidationError("InscricaoSuframa", "Os dois primeiros caracteres da inscrição SUFRAMA, NÃO pode ser '00'."));
            }
            if (!ValidarSuframaModulo11(cleanSuframa))
            {
                errors.Add(new ValidationError("InscricaoSuframa", "O dígito verificador da inscrição SUFRAMA NÃO é válido."));
            }
        }

        // 1. Validação de Razão Social
        // Jurídica ou física com característica de jurídica (Entidade.ValidarEntidadeFisicaJuridica).
        if (entidade.PessoaJuridica != null)
        {
            var razaoSocial = entidade.PessoaJuridica.RazaoSocial;
            if (!string.IsNullOrEmpty(razaoSocial))
            {
                var cleanRazao = string.Join(" ", razaoSocial.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries));
                if (cleanRazao.Length < 3)
                {
                    errors.Add(new ValidationError("RazaoSocial", "A razão social deve ter no mínimo 3 caracteres válidos."));
                }
            }
        }

        // 2. Determinação de País (Verificar bypass para estrangeiros)
        var filialPaisId = await _repository.GetPaisIdPorFilialAsync(_contexto.IdFilial, cancellationToken) ?? 1058;
        int? entidadePaisId = null;

        var comercialAddress = entidade.Enderecos.FirstOrDefault(e => e.TipoEndereco == EnderecoTipo.ComercialResidencial);
        if (comercialAddress != null)
        {
            if (comercialAddress.Cidade != null)
            {
                entidadePaisId = comercialAddress.Cidade.IdPais;
            }
            else
            {
                entidadePaisId = await _repository.GetPaisIdPorCidadeAsync(comercialAddress.IdCidade, cancellationToken);
            }
        }

        // Se o país for estrangeiro (diferente da filial), ignora todas as validações de CPF/CNPJ
        if (entidadePaisId.HasValue && entidadePaisId.Value != filialPaisId)
        {
            return errors.Count > 0 ? ValidationResult.Fail(errors.ToArray()) : ValidationResult.Ok();
        }

        // 3. Validação de Obrigatoriedade (CPFCNPJOBRIGATORIO)
        var paramObrigatorio = await _parametroRepository.GetParametroValorAsync("CPFCNPJOBRIGATORIO", cancellationToken)
            ?? await _parametroRepository.GetParametroValorAsync("CpfCnpjObrigatorio", cancellationToken);
        // Valores do enumerado TipoValidacaoCampo (GLOTIPOENUMERADO 1159): NaoValidar, Avisar, BloquearSalvar.
        var obrigatorioBloquear = string.Equals(paramObrigatorio, "BloquearSalvar", StringComparison.OrdinalIgnoreCase);
        var obrigatorioAvisar = string.Equals(paramObrigatorio, "Avisar", StringComparison.OrdinalIgnoreCase);
        entidade.MensagemValidacaoCpfCnpj = null;

        var cpfCnpjInformado = false;
        string? cpf = null;
        string? cnpj = null;

        if (entidade.PessoaFisica != null)
        {
            cpf = entidade.PessoaFisica.Cpf;
            cpfCnpjInformado = !string.IsNullOrWhiteSpace(cpf);
        }
        
        if (entidade.PessoaJuridica != null)
        {
            cnpj = entidade.PessoaJuridica.Cnpj;
            cpfCnpjInformado = cpfCnpjInformado || !string.IsNullOrWhiteSpace(cnpj);
        }

        // Se nenhum foi fornecido e a obrigatoriedade está ativa
        if (!cpfCnpjInformado)
        {
            // Determinar o campo esperado com base na presença dos objetos de detalhe
            string sCampo = (entidade.PessoaJuridica != null || entidade.TipoPessoa == EntidadeTipoPessoa.Juridica) ? "CNPJ" : "CPF";
            if (obrigatorioBloquear)
            {
                errors.Add(new ValidationError(sCampo == "CNPJ" ? "Cnpj" : "Cpf", $"Deve ser informado o {sCampo}."));
            }
            else if (obrigatorioAvisar)
            {
                // Legado GlobalUtil.ValidarCpfCnpjObrigatorio: grava e devolve o aviso para a tela.
                var rotuloTipo = sCampo == "CNPJ" ? "Juridica" : "Fisica"; // GLOTIPOENUMERADO 3 / 2
                entidade.MensagemValidacaoCpfCnpj =
                    $"Para a entidade do tipo '{rotuloTipo}' é aconselhável preenchimento do {sCampo}.";
            }
            return errors.Count > 0 ? ValidationResult.Fail(errors.ToArray()) : ValidationResult.Ok();
        }

        // 4. Validação Matemática de Dígitos (ACEITACNPJCPFINVALIDO)
        var paramAceitaInvalido = await _parametroRepository.GetParametroValorAsync("ACEITACNPJCPFINVALIDO", cancellationToken)
            ?? await _parametroRepository.GetParametroValorAsync("AceitaCnpjCpfInvalido", cancellationToken);
        // O banco grava "True"/"False" (GLOPARAMETROVALOR.VALOR); a comparação não depende de maiúsculas.
        var aceitaInvalido = string.Equals(paramAceitaInvalido, "true", StringComparison.OrdinalIgnoreCase) || paramAceitaInvalido == "1";

        if (!aceitaInvalido)
        {
            if (cpf != null)
            {
                if (!ValidarCPF(cpf))
                {
                    errors.Add(new ValidationError("Cpf", "CPF inválido."));
                }
            }
            
            if (cnpj != null)
            {
                if (!ValidarCNPJ(cnpj))
                {
                    errors.Add(new ValidationError("Cnpj", "CNPJ inválido."));
                }
            }
        }

        // 5. CPF/CNPJ já cadastrado: VerificarCpfCnpjCadastrado e TipoBloqueioCpfCnpjDuplicado (spec_entidade_parametros EP-01/02)
        await ValidarCpfCnpjCadastradoAsync(entidade, isNew, cpfCnpjAnterior, errors, cancellationToken);

        return errors.Count > 0 ? ValidationResult.Fail(errors.ToArray()) : ValidationResult.Ok();
    }

    public const string MsgClienteConsumidor = "Esta entidade é o cliente consumidor (parâmetro) e não pode ser alterada.";

    /// <summary>
    /// spec_entidade_parametros EP-04 (legado FEntidade.PermiteEditarEntidade): a entidade do parâmetro
    /// ClienteConsumidor (nível Empresa) não pode ser alterada nem excluída. Devolve o motivo, ou null.
    /// </summary>
    public async Task<string?> MotivoBloqueioExclusaoAsync(int id, CancellationToken cancellationToken = default) =>
        await _serviceProvider.GetRequiredService<EntidadeClienteService>().MotivoNaoExcluirAsync(id, cancellationToken)
        ?? await _serviceProvider.GetRequiredService<EntidadeRepresentanteService>().MotivoNaoExcluirAsync(id, cancellationToken) // RP-D3
        ?? await _serviceProvider.GetRequiredService<EntidadePapeisSimplesService>().MotivoNaoExcluirAsync(id, cancellationToken); // PC-D6, IA-D5

    public async Task<string?> MotivoBloqueioAlteracaoAsync(int id, CancellationToken cancellationToken = default)
    {
        var valor = await _parametroRepository.GetParametroValorAsync("ClienteConsumidor", _contexto.IdEmpresa, _contexto.IdFilial, cancellationToken);
        return int.TryParse(valor, out var idConsumidor) && idConsumidor > 0 && idConsumidor == id ? MsgClienteConsumidor : null;
    }

    private static bool TipoValidacao(string? valor, string nome) => string.Equals(valor?.Trim(), nome, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// EP-02 (legado EntidadeFisica/EntidadeJuridica.ValidarCpf/Cnpj): com VerificarCpfCnpjCadastrado ligado, CPF/CNPJ
    /// novo ou alterado que já exista em outra entidade do mesmo tipo de pessoa é recusado.
    /// EP-01 (legado Entidade.ValidarEntidadeFisicaJuridica): TipoBloqueioCpfCnpjDuplicado, só na inclusão, com o filtro
    /// de FisicaTipoJuridica, IE e IM, e sem contar o funcionário demitido quando a entidade é funcionário.
    /// </summary>
    internal async Task ValidarCpfCnpjCadastradoAsync(
        Entidade entidade, bool isNew, string? cpfCnpjAnterior, List<ValidationError> errors, CancellationToken cancellationToken)
    {
        entidade.AvisoBloqueioCpfCnpj = null;
        var fisica = entidade.TipoPessoa == EntidadeTipoPessoa.Fisica;
        var valor = fisica ? entidade.PessoaFisica?.Cpf : entidade.PessoaJuridica?.Cnpj;
        if (string.IsNullOrEmpty(valor))
            return;
        var campo = fisica ? "Cpf" : "Cnpj";

        var verificar = await _parametroRepository.GetParametroValorAsync("VerificarCpfCnpjCadastrado", cancellationToken);
        if (string.Equals(verificar?.Trim(), "true", StringComparison.OrdinalIgnoreCase) && (isNew || valor != cpfCnpjAnterior))
        {
            var iguais = await _repository.ListarCpfCnpjDuplicadoAsync(entidade.IdEntidade, fisica, valor, null, cancellationToken);
            var msgCadastrado = MensagemCpfCnpjDuplicado(fisica, iguais);
            if (msgCadastrado != null)
            {
                errors.Add(new ValidationError(campo, msgCadastrado));
                return;
            }
        }

        var tipo = await _parametroRepository.GetParametroValorAsync("TipoBloqueioCpfCnpjDuplicado", cancellationToken);
        var avisar = TipoValidacao(tipo, "Avisar");
        var bloquear = TipoValidacao(tipo, "BloquearSalvar");
        // NaoValidar ou sem valor: o legado não confere. Na alteração, o legado não barra nem avisa.
        if (!isNew || (!avisar && !bloquear))
            return;

        var filtro = new FiltroInscricaoDuplicado(
            entidade.PessoaFisica?.FisicaTipoJuridica == true, entidade.InscricaoEstadual, entidade.InscricaoMunicipal);
        var duplicadas = new List<EntidadeCpfCnpjDuplicado>();
        foreach (var d in await _repository.ListarCpfCnpjDuplicadoAsync(entidade.IdEntidade, fisica, valor, filtro, cancellationToken))
        {
            if (d.Funcionario && entidade.IsFuncionario
                && await _repository.FuncionarioDemitidoAsync(d.IdEntidade, _contexto.IdFilial, cancellationToken))
                continue;
            duplicadas.Add(d);
        }

        var msg = MensagemCpfCnpjDuplicado(fisica, duplicadas);
        if (msg == null)
            return;
        if (avisar)
            entidade.AvisoBloqueioCpfCnpj = msg;
        else
            errors.Add(new ValidationError(campo, msg));
    }

    /// <summary>Mensagem do legado (AcessoGlobalFactory.GetValidacaoEntidadeDuplicada); null sem duplicadas.</summary>
    internal static string? MensagemCpfCnpjDuplicado(bool pessoaFisica, IEnumerable<EntidadeCpfCnpjDuplicado> duplicadas)
    {
        string? linhas = null;
        foreach (var e in duplicadas)
        {
            var nome = e.Nome;
            var ie = " ";
            var im = " ";
            if (e.Juridica || e.FisicaTipoJuridica)
            {
                if (!string.IsNullOrEmpty(e.RazaoSocial))
                    nome = $"{nome} ({e.RazaoSocial})";
                ie = string.IsNullOrEmpty(e.InscricaoEstadual) ? ie : $"IE: {e.InscricaoEstadual}";
                im = string.IsNullOrEmpty(e.InscricaoMunicipal) ? im : $"IM: {e.InscricaoMunicipal}";
            }
            var ativo = e.Ativo ? "Ativo" : "Inativo";
            linhas += $"{e.IdEntidade} - {nome}  {ativo}  {ie}  {im}\r\n";
        }
        if (linhas == null)
            return null;
        var campo = pessoaFisica ? "CPF" : "CNPJ";
        return $"{campo} já informado para a(s) seguinte(s) entidade(s):\r\n\r\n{linhas}";
    }

    internal static bool ValidarCPF(string cpf)
    {
        if (string.IsNullOrWhiteSpace(cpf)) return false;

        var cleanCpf = new string(cpf.Where(char.IsDigit).ToArray());
        if (cleanCpf.Length != 11) return false;

        if (cleanCpf.Distinct().Count() == 1) return false;

        var tempCpf = cleanCpf[..9];
        var sum = 0;
        int[] multiplier1 = { 10, 9, 8, 7, 6, 5, 4, 3, 2 };
        for (int i = 0; i < 9; i++)
            sum += (tempCpf[i] - '0') * multiplier1[i];

        var r = sum % 11;
        var digit1 = r < 2 ? 0 : 11 - r;

        tempCpf += digit1;
        sum = 0;
        int[] multiplier2 = { 11, 10, 9, 8, 7, 6, 5, 4, 3, 2 };
        for (int i = 0; i < 10; i++)
            sum += (tempCpf[i] - '0') * multiplier2[i];

        r = sum % 11;
        var digit2 = r < 2 ? 0 : 11 - r;

        return cleanCpf.EndsWith($"{digit1}{digit2}");
    }

    private static bool ValidarCNPJ(string cnpj)
    {
        if (string.IsNullOrWhiteSpace(cnpj)) return false;

        var cleanCnpj = new string(cnpj.Where(char.IsDigit).ToArray());
        if (cleanCnpj.Length != 14) return false;

        if (cleanCnpj.Distinct().Count() == 1) return false;

        int[] multiplier1 = { 5, 4, 3, 2, 9, 8, 7, 6, 5, 4, 3, 2 };
        var tempCnpj = cleanCnpj[..12];
        var sum = 0;
        for (int i = 0; i < 12; i++)
            sum += (tempCnpj[i] - '0') * multiplier1[i];

        var r = sum % 11;
        var digit1 = r < 2 ? 0 : 11 - r;

        tempCnpj += digit1;
        int[] multiplier2 = { 6, 5, 4, 3, 2, 9, 8, 7, 6, 5, 4, 3, 2 };
        sum = 0;
        for (int i = 0; i < 13; i++)
            sum += (tempCnpj[i] - '0') * multiplier2[i];

        r = sum % 11;
        var digit2 = r < 2 ? 0 : 11 - r;

        return cleanCnpj.EndsWith($"{digit1}{digit2}");
    }

    private static bool ValidarSuframaModulo11(string suframa)
    {
        if (suframa.Length != 9) return false;
        
        int sum = 0;
        for (int i = 0; i < 8; i++)
        {
            int digit = suframa[i] - '0';
            int weight = 9 - i;
            sum += digit * weight;
        }

        int remainder = sum % 11;
        int dv = 11 - remainder;
        if (dv >= 10) dv = 0;

        return dv == (suframa[8] - '0');
    }

    public async Task<PagedResult<Entidade>> ListarPaginadoAsync(
        int pagina, 
        int registrosPorPagina, 
        string ordenarPor, 
        string direcaoOrdenacao, 
        string termoBusca, 
        string papelFiltro, 
        int? tipoPessoa = null,
        CancellationToken cancellationToken = default)
    {
        return await _repository.ListarPaginadoAsync(pagina, registrosPorPagina, ordenarPor, direcaoOrdenacao, termoBusca, papelFiltro, tipoPessoa, cancellationToken);
    }

    public async Task<Entidade?> ObterCompletoPorIdAsync(int id, CancellationToken cancellationToken = default)
    {
        return await _repository.GetCompletoPorIdAsync(id, cancellationToken);
    }

    public async Task<Result<Entidade>> SalvarCompletoAsync(SalvarEntidadeDto dto, CancellationToken cancellationToken = default)
    {
        using var transaction = await _context.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            var tipoEnum = dto.TipoPessoa == (int)EntidadeTipoPessoa.Juridica ? EntidadeTipoPessoa.Juridica : EntidadeTipoPessoa.Fisica;
            var entidade = new Entidade
            {
                Nome = dto.Nome, // OP-DG-03: o Nome é o Nome (a razão social vai para a jurídica)
                Email = dto.Email,
                EmailNFE = dto.EmailNFE,
                EmailFinanceiro = dto.EmailFinanceiro,
                EmailVenda = dto.EmailVenda,
                EmailCompra = dto.EmailCompra,
                HomePage = dto.HomePage,
                Observacao = dto.Observacao,
                InscricaoEstadual = dto.InscricaoEstadual,
                InscricaoMunicipal = dto.InscricaoMunicipal,
                InscricaoSuframa = dto.InscricaoSuframa,
                Ativo = dto.Ativo,
                TipoPessoa = tipoEnum,
                IsCliente = dto.IsCliente,
                IsFornecedor = dto.IsFornecedor,
                IsTransportadora = dto.IsTransportadora,
                IsComissionado = dto.IsComissionado,
                IsAgenciaBancaria = dto.IsAgencia,
                IsInstituicaoFinanceira = dto.IsFinanceira,
                IsFilial = dto.IsFilial,
                IsFuncionario = dto.IsFuncionario,
                IsObra = dto.IsObra,
                IsRepresentante = dto.IsRepresentante,
                IsOutro = dto.IsOutro,
                IsProspecto = dto.IsProspecto,
                IsContador = dto.IsContador,
                IsAluno = dto.IsAluno,
                IsProfessor = dto.IsProfessor,
                IsIntermediadorComercial = dto.IsIntermediador,
                IdUsuarioInclusao = _contexto.IdUsuario,
                DataInclusao = DateTime.Today,
                HoraInclusao = DateTime.Now
            };

            // Dados gerais da física e da jurídica (spec_entidade_dados_gerais RV-39a).
            var sexoPadrao = EntidadeDadosGerais.LerSexoPadrao(await _parametroRepository.GetParametroValorAsync(
                EntidadeDadosGerais.ParSexoPadrao, _contexto.IdEmpresa, _contexto.IdFilial, cancellationToken));
            // Tipo específico (RV-39b: OP-TE-01/02, VAL-TE-01/02).
            var te = await PrepararTipoEspecificoAsync(dto, entidade.TipoPessoa, inclusao: true, cancellationToken);
            dto = te.Dto;
            entidade.IdTipoEspecificoEntidade = te.IdTipo;
            var errosDados = EntidadeDadosGerais.Aplicar(entidade, dto, 0, inclusao: true, sexoPadrao, DateTime.Today);
            errosDados.InsertRange(0, te.Erros);
            if (errosDados.Count > 0)
            {
                await transaction.RollbackAsync(cancellationToken);
                return Result<Entidade>.Fail(errosDados.ToArray());
            }

            entidade.IdEntidade = await _geradorSequencial.ProximoAsync("Entidade", SequencialTipo.Geral, cancellationToken);
            if (entidade.PessoaFisica != null) entidade.PessoaFisica.IdEntidade = entidade.IdEntidade;
            if (entidade.PessoaJuridica != null) entidade.PessoaJuridica.IdEntidade = entidade.IdEntidade;

            // Endereços (spec_entidade_enderecos OP-EN-12).
            var enderecos = await PrepararEnderecosAsync(entidade.IdEntidade, dto.Enderecos ?? [], [], cancellationToken);
            if (enderecos.Erros.Count > 0)
            {
                await transaction.RollbackAsync(cancellationToken);
                return Result<Entidade>.Fail(enderecos.Erros.ToArray());
            }
            entidade.DefinirEnderecos(enderecos.Lista);
            entidade.AvisoBairro = enderecos.Aviso;

            // Telefones e contatos (spec_entidade_telefones_contatos OP-TE-03 / OP-CO-03).
            var fones = await PrepararTelefonesContatosAsync(entidade.IdEntidade, dto.Telefones ?? [], dto.Contatos ?? [], [], [], cancellationToken);
            if (fones.Erros.Count > 0)
            {
                await transaction.RollbackAsync(cancellationToken);
                return Result<Entidade>.Fail(fones.Erros.ToArray());
            }
            entidade.DefinirTelefones(fones.Telefones);
            entidade.DefinirContatos(fones.Contatos);

            // CNAEs da jurídica e empresas vinculadas (spec_entidade_cnaes_empresas OP-CN-03/04, OP-EE-01).
            var cnaes = await PrepararCnaesAsync(entidade.IdEntidade, entidade.PessoaJuridica != null ? dto.Cnaes ?? [] : [], [], cancellationToken);
            if (cnaes.Erros.Count > 0)
            {
                await transaction.RollbackAsync(cancellationToken);
                return Result<Entidade>.Fail(cnaes.Erros.ToArray());
            }
            if (entidade.PessoaJuridica != null)
            {
                entidade.PessoaJuridica.Cnaes = cnaes.Lista;
                entidade.PessoaJuridica.IdCnaePrincipal = EntidadeCnaeEmpresaService.CnaePrincipal(cnaes.Lista);
            }
            entidade.DefinirEmpresas(await _serviceProvider.GetRequiredService<EntidadeCnaeEmpresaService>()
                .EmpresasDaInclusaoAsync(entidade.IdEntidade, cancellationToken));

            var validation = await ValidarEntidadeAsync(entidade, isNew: true, cancellationToken);
            if (!validation.IsValid)
            {
                await transaction.RollbackAsync(cancellationToken);
                return Result<Entidade>.Fail(validation.Errors.ToArray());
            }

            await _repository.AddAsync(entidade, cancellationToken);
            await _repository.SaveChangesAsync(cancellationToken);

            var errosPapeis = await ProcessarPapeisAsync(entidade.IdEntidade, dto, isNew: true, cancellationToken);
            if (errosPapeis.Count > 0)
            {
                await transaction.RollbackAsync(cancellationToken);
                return Result<Entidade>.Fail(errosPapeis.ToArray());
            }
            // spec_entidade_prospecto_outro_contador PC-D5: aviso da jurídica contadora sem nome ou CPF.
            entidade.AvisoContador = await _serviceProvider.GetRequiredService<EntidadePapeisSimplesService>()
                .AvisoContadorAsync(entidade.IdEntidade, cancellationToken);
            entidade.AvisoAgencia = await _serviceProvider.GetRequiredService<EntidadePapeisSimplesService>()
                .AvisoAgenciaAsync(entidade.IdEntidade, cancellationToken); // IA-D4

            await transaction.CommitAsync(cancellationToken);
            return Result<Entidade>.Ok(entidade);
        }
        catch (Exception ex)
        {
            await transaction.RollbackAsync(cancellationToken);
            _logger.LogError(ex, "Erro ao gravar dados completos da entidade. Rollback executado.");
            throw;
        }
    }

    public async Task<Result<Entidade>> AtualizarCompletoAsync(int id, SalvarEntidadeDto dto, CancellationToken cancellationToken = default)
    {
        using var transaction = await _context.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            var bloqueio = await MotivoBloqueioAlteracaoAsync(id, cancellationToken);
            if (bloqueio != null)
            {
                await transaction.RollbackAsync(cancellationToken);
                return Result<Entidade>.Fail(new ValidationError("IdEntidade", bloqueio));
            }

            var entidade = await _repository.GetCompletoPorIdAsync(id, cancellationToken);
            if (entidade == null)
            {
                return Result<Entidade>.Fail(new ValidationError("IdEntidade", $"Entidade com ID {id} não encontrada para atualização."));
            }
            var cpfCnpjAnterior = entidade.TipoPessoa == EntidadeTipoPessoa.Fisica ? entidade.PessoaFisica?.Cpf : entidade.PessoaJuridica?.Cnpj;
            var juridicaGravada = entidade.PessoaJuridica; // spec_entidade_cnaes_empresas: CNAEs gravados
            var cnaesGravados = juridicaGravada?.Cnaes.ToList() ?? [];
            var empresasGravadas = entidade.Empresas.ToList();

            var tipoEnum = dto.TipoPessoa == (int)EntidadeTipoPessoa.Juridica ? EntidadeTipoPessoa.Juridica : EntidadeTipoPessoa.Fisica;

            entidade.Nome = dto.Nome; // OP-DG-03
            entidade.Email = dto.Email;
            entidade.EmailNFE = dto.EmailNFE;
            entidade.EmailFinanceiro = dto.EmailFinanceiro;
            entidade.EmailVenda = dto.EmailVenda;
            entidade.EmailCompra = dto.EmailCompra;
            entidade.HomePage = dto.HomePage;
            entidade.Observacao = dto.Observacao;
            entidade.InscricaoEstadual = dto.InscricaoEstadual;
            entidade.InscricaoMunicipal = dto.InscricaoMunicipal;
            entidade.InscricaoSuframa = dto.InscricaoSuframa;
            entidade.Ativo = dto.Ativo;
            entidade.TipoPessoa = tipoEnum;
            entidade.IsCliente = dto.IsCliente;
            entidade.IsFornecedor = dto.IsFornecedor;
            entidade.IsTransportadora = dto.IsTransportadora;
            entidade.IsComissionado = dto.IsComissionado;
            entidade.IsAgenciaBancaria = dto.IsAgencia;
            entidade.IsInstituicaoFinanceira = dto.IsFinanceira;
            entidade.IsFilial = dto.IsFilial;
            entidade.IsFuncionario = dto.IsFuncionario;
            entidade.IsObra = dto.IsObra;
            entidade.IsRepresentante = dto.IsRepresentante;
            entidade.IsOutro = dto.IsOutro;
            entidade.IsProspecto = dto.IsProspecto;
            entidade.IsContador = dto.IsContador;
            entidade.IsAluno = dto.IsAluno;
            entidade.IsProfessor = dto.IsProfessor;
            entidade.IsIntermediadorComercial = dto.IsIntermediador;

            entidade.IdUsuarioAlteracao = _contexto.IdUsuario;
            entidade.DataAlteracao = DateTime.Today;
            entidade.HoraAlteracao = DateTime.Now;

            // Dados gerais da física e da jurídica (spec_entidade_dados_gerais RV-39a).
            var te = await PrepararTipoEspecificoAsync(dto, entidade.TipoPessoa, inclusao: false, cancellationToken);
            dto = te.Dto;
            entidade.IdTipoEspecificoEntidade = te.IdTipo;
            var errosDados = EntidadeDadosGerais.Aplicar(entidade, dto, id, inclusao: false, null, DateTime.Today);
            errosDados.InsertRange(0, te.Erros);
            if (errosDados.Count > 0)
            {
                await transaction.RollbackAsync(cancellationToken);
                return Result<Entidade>.Fail(errosDados.ToArray());
            }

            // Endereços (spec_entidade_enderecos OP-EN-12): sem lista, os gravados ficam e são conferidos.
            var gravados = entidade.Enderecos.ToList();
            var listaDto = dto.Enderecos ?? gravados.Select(ParaDto).ToList();
            var enderecos = await PrepararEnderecosAsync(id, listaDto, gravados, cancellationToken);
            if (enderecos.Erros.Count > 0)
            {
                await transaction.RollbackAsync(cancellationToken);
                return Result<Entidade>.Fail(enderecos.Erros.ToArray());
            }
            RastrearEnderecos(id, enderecos.Lista, enderecos.Excluir, gravados);
            entidade.DefinirEnderecos(enderecos.Lista);
            entidade.AvisoBairro = enderecos.Aviso;

            // Telefones e contatos (spec_entidade_telefones_contatos OP-TE-03 / OP-CO-03): sem lista, os gravados
            // ficam e são conferidos.
            var fonesGravados = entidade.Telefones.ToList();
            var contatosGravados = entidade.Contatos.ToList();
            var fones = await PrepararTelefonesContatosAsync(id,
                dto.Telefones ?? fonesGravados.Select(EntidadeTelefoneContatoService.ParaDto).ToList(),
                dto.Contatos ?? contatosGravados.Select(EntidadeTelefoneContatoService.ParaDto).ToList(),
                fonesGravados, contatosGravados, cancellationToken);
            if (fones.Erros.Count > 0)
            {
                await transaction.RollbackAsync(cancellationToken);
                return Result<Entidade>.Fail(fones.Erros.ToArray());
            }
            RastrearTelefonesContatos(id, fones, fonesGravados, contatosGravados);
            entidade.DefinirTelefones(fones.Telefones);
            entidade.DefinirContatos(fones.Contatos);

            // CNAEs (OP-CN-03/04): só pessoa jurídica (ED-D5); sem lista, os gravados ficam. Empresas (VAL-EE-01..06,
            // OP-EE-02): sem lista ou com DisponibilizaEntidadeEmpresa ligado, as gravadas ficam.
            var juridica = tipoEnum == EntidadeTipoPessoa.Juridica;
            var cnaes = await PrepararCnaesAsync(id,
                juridica ? dto.Cnaes ?? cnaesGravados.Select(EntidadeCnaeEmpresaService.ParaDto).ToList() : [],
                cnaesGravados, cancellationToken);
            if (cnaes.Erros.Count > 0)
            {
                await transaction.RollbackAsync(cancellationToken);
                return Result<Entidade>.Fail(cnaes.Erros.ToArray());
            }
            var empresas = await _serviceProvider.GetRequiredService<EntidadeCnaeEmpresaService>()
                .EmpresasDaAlteracaoAsync(id, dto.Empresas, empresasGravadas, cancellationToken);
            if (empresas.Erros.Count > 0)
            {
                await transaction.RollbackAsync(cancellationToken);
                return Result<Entidade>.Fail(empresas.Erros.ToArray());
            }
            RastrearCnaesEmpresas(id, cnaes, cnaesGravados, juridica && juridicaGravada != null ? entidade.PessoaJuridica : null,
                empresas.Lista, empresas.Excluir, empresasGravadas);
            if (entidade.PessoaJuridica != null)
            {
                entidade.PessoaJuridica.Cnaes = cnaes.Lista;
                entidade.PessoaJuridica.IdCnaePrincipal = EntidadeCnaeEmpresaService.CnaePrincipal(cnaes.Lista);
            }
            entidade.DefinirEmpresas(empresas.Lista);

            var validation = await ValidarEntidadeAsync(entidade, isNew: false, cancellationToken, cpfCnpjAnterior);
            if (!validation.IsValid)
            {
                await transaction.RollbackAsync(cancellationToken);
                return Result<Entidade>.Fail(validation.Errors.ToArray());
            }

            await _repository.UpdateAsync(entidade, cancellationToken);
            await _repository.SaveChangesAsync(cancellationToken);

            var errosPapeis = await ProcessarPapeisAsync(entidade.IdEntidade, dto, isNew: false, cancellationToken);
            if (errosPapeis.Count > 0)
            {
                await transaction.RollbackAsync(cancellationToken);
                return Result<Entidade>.Fail(errosPapeis.ToArray());
            }
            // spec_entidade_prospecto_outro_contador PC-D5: aviso da jurídica contadora sem nome ou CPF.
            entidade.AvisoContador = await _serviceProvider.GetRequiredService<EntidadePapeisSimplesService>()
                .AvisoContadorAsync(entidade.IdEntidade, cancellationToken);
            entidade.AvisoAgencia = await _serviceProvider.GetRequiredService<EntidadePapeisSimplesService>()
                .AvisoAgenciaAsync(entidade.IdEntidade, cancellationToken); // IA-D4

            await transaction.CommitAsync(cancellationToken);
            return Result<Entidade>.Ok(entidade);
        }
        catch (DbUpdateException ex) when (_serviceProvider.GetService<IViolacaoChaveEstrangeira>()?.Eh(ex) == true)
        {
            // EN-D5: endereço excluído que outra tabela usa (CTe, NFS-e, recebimento) — a FK do banco recusa.
            await transaction.RollbackAsync(cancellationToken);
            return Result<Entidade>.Fail(new ValidationError("Enderecos", CadastroRegras.MsgEmUso));
        }
        catch (Exception ex)
        {
            await transaction.RollbackAsync(cancellationToken);
            _logger.LogError(ex, "Erro ao atualizar dados completos da entidade. Rollback executado.");
            throw;
        }
    }

    /// <summary>Endereço gravado → dto (gravação sem a lista: os gravados ficam como estão).</summary>
    private static SalvarEntidadeEnderecoDto ParaDto(EntidadeEndereco e) => new()
    {
        IdEntidadeEndereco = e.IdEntidadeEndereco, TipoEndereco = (int)e.TipoEndereco, Ativo = e.Ativo, Padrao = e.Padrao,
        Cep = e.Cep, IdCidade = e.IdCidade, IdTipoLogradouro = e.IdTipoLogradouro, Logradouro = e.Logradouro,
        Numero = e.Numero, Complemento = e.Complemento, IdBairro = e.IdBairro, CaixaPostal = e.CaixaPostal,
    };

    /// <summary>
    /// OP-EN-10..12 e VAL-EN-01, 02, 05..07, 10..14 (spec_entidade_enderecos): a lista como vai ficar, os ids gravados
    /// que saem, o aviso do bairro e os erros. Endereço com id que não é desta entidade conta como novo.
    /// </summary>
    internal async Task<(List<EntidadeEndereco> Lista, List<int> Excluir, string? Aviso, List<ValidationError> Erros)> PrepararEnderecosAsync(
        int idEntidade, IReadOnlyList<SalvarEntidadeEnderecoDto> dto, IReadOnlyList<EntidadeEndereco> gravados, CancellationToken ct)
    {
        var regras = _serviceProvider.GetRequiredService<EntidadeEnderecoService>();
        var idsGravados = gravados.Select(g => g.IdEntidadeEndereco).ToHashSet();
        var lista = dto.Select(d => EntidadeEnderecoService.ParaEntidade(idEntidade,
            d.IdEntidadeEndereco is int i && idsGravados.Contains(i) ? d : d with { IdEntidadeEndereco = null })).ToList();

        var erros = await regras.ValidarItensAsync(lista, ct);
        if (erros.Count > 0) return (lista, [], null, erros);

        var (erro, aviso) = EntidadeEnderecoService.ValidarLista(lista, await regras.AcaoBairroAsync(ct));
        if (erro != null) return (lista, [], null, [new ValidationError("Enderecos", erro)]);

        var ficam = lista.Where(e => e.IdEntidadeEndereco > 0).Select(e => e.IdEntidadeEndereco).ToHashSet();
        var excluir = idsGravados.Where(i => !ficam.Contains(i)).ToList();
        foreach (var i in excluir)
        {
            var motivo = await regras.MotivoNaoExcluirAsync(i, ct);
            if (motivo != null) return (lista, [], null, [new ValidationError("Enderecos", motivo)]);
        }

        foreach (var e in lista)
        {
            e.EnderecoCompleto = EntidadeEnderecoService.EnderecoCompleto(e); // OP-EN-10
            if (e.IdEntidadeEndereco <= 0)
                e.IdEntidadeEndereco = await _geradorSequencial.ProximoAsync("EntidadeEndereco", SequencialTipo.Geral, ct);
        }
        return (lista, excluir, aviso, []);
    }

    /// <summary>OP-EN-12 na alteração: gravado fica Update, novo Add, tirado da lista Remove (stub sem navegações).</summary>
    internal void RastrearEnderecos(int idEntidade, IEnumerable<EntidadeEndereco> lista, IEnumerable<int> excluir,
        IEnumerable<EntidadeEndereco> gravados)
    {
        var idsGravados = gravados.Select(g => g.IdEntidadeEndereco).ToHashSet();
        foreach (var e in lista)
        {
            if (idsGravados.Contains(e.IdEntidadeEndereco)) _context.EntidadeEnderecos.Update(e);
            else _context.EntidadeEnderecos.Add(e);
        }
        foreach (var idExcluir in excluir) // stub: não prende cidade/bairro no contexto
            _context.EntidadeEnderecos.Remove(new EntidadeEndereco { IdEntidadeEndereco = idExcluir, IdEntidade = idEntidade });
    }

    /// <summary>Telefones e contatos como vão ficar, os ids gravados que saem e os erros.</summary>
    internal sealed record TelefonesContatos(List<EntidadeTelefone> Telefones, List<EntidadeContato> Contatos,
        List<int> ExcluirTelefones, List<int> ExcluirContatos, List<ValidationError> Erros);

    /// <summary>
    /// OP-TE-02/03, OP-CO-02/03, VAL-TE-01..02 e VAL-CO-01..06 (spec_entidade_telefones_contatos). Item com id que não é
    /// desta entidade conta como novo; novo recebe o id pelos sequenciais EntidadeTelefone e EntidadeContato.
    /// </summary>
    internal async Task<TelefonesContatos> PrepararTelefonesContatosAsync(int idEntidade,
        IReadOnlyList<SalvarEntidadeTelefoneDto> telefonesDto, IReadOnlyList<SalvarEntidadeContatoDto> contatosDto,
        IReadOnlyList<EntidadeTelefone> telefonesGravados, IReadOnlyList<EntidadeContato> contatosGravados, CancellationToken ct)
    {
        var regras = _serviceProvider.GetRequiredService<EntidadeTelefoneContatoService>();
        var idsTel = telefonesGravados.Select(g => g.IdEntidadeTelefone).ToHashSet();
        var idsCont = contatosGravados.Select(g => g.IdEntidadeContato).ToHashSet();
        var telefones = telefonesDto.Select(d => EntidadeTelefoneContatoService.ParaEntidade(idEntidade,
            d.IdEntidadeTelefone is int i && idsTel.Contains(i) ? d : d with { IdEntidadeTelefone = null })).ToList();
        var contatos = contatosDto.Select(d => EntidadeTelefoneContatoService.ParaEntidade(idEntidade,
            d.IdEntidadeContato is int i && idsCont.Contains(i) ? d : d with { IdEntidadeContato = null })).ToList();

        var erros = EntidadeTelefoneContatoService.ValidarTelefones(telefones);
        erros.AddRange(await regras.ValidarContatosAsync(contatos, ct));
        if (erros.Count > 0) return new(telefones, contatos, [], [], erros);

        foreach (var t in telefones.Where(t => t.IdEntidadeTelefone <= 0))
            t.IdEntidadeTelefone = await _geradorSequencial.ProximoAsync("EntidadeTelefone", SequencialTipo.Geral, ct);
        foreach (var c in contatos.Where(c => c.IdEntidadeContato <= 0))
            c.IdEntidadeContato = await _geradorSequencial.ProximoAsync("EntidadeContato", SequencialTipo.Geral, ct);

        var ficamTel = telefones.Select(t => t.IdEntidadeTelefone).ToHashSet();
        var ficamCont = contatos.Select(c => c.IdEntidadeContato).ToHashSet();
        return new(telefones, contatos, idsTel.Where(i => !ficamTel.Contains(i)).ToList(),
            idsCont.Where(i => !ficamCont.Contains(i)).ToList(), []);
    }

    /// <summary>OP-TE-03 / OP-CO-03 na alteração: gravado fica Update, novo Add, tirado da lista Remove (stub).</summary>
    internal void RastrearTelefonesContatos(int idEntidade, TelefonesContatos lista,
        IEnumerable<EntidadeTelefone> telefonesGravados, IEnumerable<EntidadeContato> contatosGravados)
    {
        var idsTel = telefonesGravados.Select(g => g.IdEntidadeTelefone).ToHashSet();
        foreach (var t in lista.Telefones)
        {
            if (idsTel.Contains(t.IdEntidadeTelefone)) _context.EntidadeTelefones.Update(t);
            else _context.EntidadeTelefones.Add(t);
        }
        foreach (var i in lista.ExcluirTelefones)
            _context.EntidadeTelefones.Remove(new EntidadeTelefone { IdEntidadeTelefone = i, IdEntidade = idEntidade });

        var idsCont = contatosGravados.Select(g => g.IdEntidadeContato).ToHashSet();
        foreach (var c in lista.Contatos) // montados do dto: sem a navegação do tipo de contato
        {
            if (idsCont.Contains(c.IdEntidadeContato)) _context.EntidadeContatos.Update(c);
            else _context.EntidadeContatos.Add(c);
        }
        foreach (var i in lista.ExcluirContatos)
            _context.EntidadeContatos.Remove(new EntidadeContato { IdEntidadeContato = i, IdEntidade = idEntidade });
    }

    /// <summary>CNAEs como vão ficar, os ids gravados que saem e os erros.</summary>
    internal sealed record CnaesPreparados(List<EntidadeJuridicaCnae> Lista, List<int> Excluir, List<ValidationError> Erros);

    /// <summary>
    /// OP-CN-04 e VAL-CN-01..03 (spec_entidade_cnaes_empresas). CNAE com id que não é desta entidade conta como novo;
    /// novo recebe o id pelo sequencial EntidadeJuridicaCnae (o gerador cria o sequencial na primeira vez, como o legado).
    /// </summary>
    internal async Task<CnaesPreparados> PrepararCnaesAsync(int idEntidade, IReadOnlyList<SalvarEntidadeCnaeDto> dto,
        IReadOnlyList<EntidadeJuridicaCnae> gravados, CancellationToken ct)
    {
        var regras = _serviceProvider.GetRequiredService<EntidadeCnaeEmpresaService>();
        var ids = gravados.Select(g => g.IdEntidadeJuridicaCnae).ToHashSet();
        var lista = dto.Select(d => EntidadeCnaeEmpresaService.ParaEntidade(idEntidade,
            d.IdEntidadeJuridicaCnae is int i && ids.Contains(i) ? d : d with { IdEntidadeJuridicaCnae = null })).ToList();

        var erros = await regras.ValidarCnaesAsync(lista, ct);
        if (erros.Count > 0) return new(lista, [], erros);

        foreach (var c in lista.Where(c => c.IdEntidadeJuridicaCnae <= 0))
            c.IdEntidadeJuridicaCnae = await _geradorSequencial.ProximoAsync("EntidadeJuridicaCnae", SequencialTipo.Geral, ct);
        var ficam = lista.Select(c => c.IdEntidadeJuridicaCnae).ToHashSet();
        return new(lista, ids.Where(i => !ficam.Contains(i)).ToList(), []);
    }

    /// <summary>
    /// OP-CN-03/04 e OP-EE-02 na alteração: gravado fica Update, novo Add, tirado da lista Remove (stub). A jurídica
    /// gravada é marcada como alterada para gravar o IDGLOCNAEPRINCIPAL.
    /// </summary>
    internal void RastrearCnaesEmpresas(int idEntidade, CnaesPreparados cnaes, IEnumerable<EntidadeJuridicaCnae> cnaesGravados,
        DadosPessoaJuridica? juridica, IEnumerable<EntidadeEmpresa> empresas, IEnumerable<int> excluirEmpresas,
        IEnumerable<EntidadeEmpresa> empresasGravadas)
    {
        var idsCnae = cnaesGravados.Select(g => g.IdEntidadeJuridicaCnae).ToHashSet();
        foreach (var c in cnaes.Lista) // montados do dto: sem a navegação do CNAE
        {
            if (idsCnae.Contains(c.IdEntidadeJuridicaCnae)) _context.EntidadeJuridicaCnaes.Update(c);
            else _context.EntidadeJuridicaCnaes.Add(c);
        }
        foreach (var i in cnaes.Excluir)
            _context.EntidadeJuridicaCnaes.Remove(new EntidadeJuridicaCnae { IdEntidadeJuridicaCnae = i, IdEntidade = idEntidade });

        if (juridica != null)
        {
            // A lista nova antes de rastrear a jurídica: os CNAEs gravados (sem rastreio) não podem ficar na navegação.
            juridica.Cnaes = cnaes.Lista;
            juridica.IdCnaePrincipal = EntidadeCnaeEmpresaService.CnaePrincipal(cnaes.Lista);
            var entrada = _context.Entry(juridica);
            if (entrada.State == EntityState.Detached) entrada.State = EntityState.Modified;
        }

        var idsEmpresa = empresasGravadas.Select(g => g.IdEmpresa).ToHashSet();
        foreach (var e in empresas)
        {
            if (idsEmpresa.Contains(e.IdEmpresa)) _context.EntidadeEmpresas.Update(e);
            else _context.EntidadeEmpresas.Add(e);
        }
        foreach (var i in excluirEmpresas)
            _context.EntidadeEmpresas.Remove(new EntidadeEmpresa { IdEmpresa = i, IdEntidade = idEntidade });
    }

    public async Task ExcluirAsync(int id, CancellationToken cancellationToken = default)
    {
        using var transaction = await _context.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            var entidade = await _repository.GetByIdAsync(id, cancellationToken);
            if (entidade == null) return;

            // CL-12: o cliente e as linhas de filial e de empresa.
            await _serviceProvider.GetRequiredService<EntidadeClienteService>().ExcluirAsync(id, cancellationToken);
            await _serviceProvider.GetRequiredService<EntidadeRepresentanteService>().ExcluirAsync(id, cancellationToken);
            await _serviceProvider.GetRequiredService<EntidadePapeisSimplesService>().ExcluirAsync(id, cancellationToken);

            // OP-FN-03: as contas, os representantes e o fornecedor.
            await _serviceProvider.GetRequiredService<EntidadeFornecedorService>().ExcluirAsync(id, cancellationToken);

            var funcionarioRepo = _serviceProvider.GetRequiredService<IFuncionarioRepository>();
            var funcionario = await funcionarioRepo.GetByIdAsync(id, cancellationToken);
            if (funcionario != null) await _serviceProvider.GetRequiredService<IFuncionarioService>().ExcluirAsync(id, cancellationToken);

            var transportadoraRepo = _serviceProvider.GetRequiredService<ITransportadoraRepository>();
            var transportadora = await transportadoraRepo.GetByIdAsync(id, cancellationToken);
            if (transportadora != null) await _serviceProvider.GetRequiredService<ITransportadoraService>().ExcluirAsync(id, cancellationToken);

            await _repository.DeleteAsync(entidade, cancellationToken);
            await _repository.SaveChangesAsync(cancellationToken);

            await transaction.CommitAsync(cancellationToken);
        }
        catch (Exception ex)
        {
            await transaction.RollbackAsync(cancellationToken);
            _logger.LogError(ex, "Erro ao excluir entidade {IdEntidade}. Rollback executado.", id);
            throw;
        }
    }

    private Task<string?> ParametroDaEmpresaAsync(string chave, CancellationToken ct) =>
        _parametroRepository.GetParametroValorAsync(chave, _contexto.IdEmpresa, _contexto.IdFilial, ct);

    private Task<TipoEspecificoEntidade?> ObterTipoEspecificoAsync(int id, CancellationToken ct) =>
        _context.TiposEspecificoEntidade.AsNoTracking().FirstOrDefaultAsync(t => t.IdTipoEspecificoEntidade == id, ct);

    /// <summary>
    /// RV-39b: o tipo específico que vai ser gravado. Na inclusão sem tipo informado vale o padrão do PAR-48/49
    /// (OP-TE-01), conferido pela VAL-TE-01; o tipo é conferido pela VAL-TE-02; tipo de física com "Auto marcar"
    /// marca a característica de jurídica (OP-TE-02), antes dos Dados gerais.
    /// </summary>
    internal async Task<(SalvarEntidadeDto Dto, int? IdTipo, List<ValidationError> Erros)> PrepararTipoEspecificoAsync(
        SalvarEntidadeDto dto, EntidadeTipoPessoa tipoPessoa, bool inclusao, CancellationToken ct)
    {
        var erros = new List<ValidationError>();
        var id = dto.IdTipoEspecificoEntidade is > 0 ? dto.IdTipoEspecificoEntidade : null;
        if (inclusao)
        {
            var idParametro = EntidadeTipoEspecifico.LerPadrao(
                await ParametroDaEmpresaAsync(EntidadeTipoEspecifico.ParametroPadrao(tipoPessoa), ct));
            var tipoParametro = idParametro is { } p ? await ObterTipoEspecificoAsync(p, ct) : null;
            var padrao = EntidadeTipoEspecifico.Padrao(idParametro, tipoParametro, tipoPessoa, erros);
            id ??= padrao;
        }

        var tipo = id is { } i ? await ObterTipoEspecificoAsync(i, ct) : null;
        EntidadeTipoEspecifico.ValidarTipo(id, tipo, tipoPessoa, erros);
        if (EntidadeTipoEspecifico.MarcaCaracteristica(tipo, tipoPessoa) && !dto.FisicaTipoJuridica)
            dto = dto with { FisicaTipoJuridica = true };
        return (dto, id, erros);
    }

    /// <summary>
    /// Sincroniza as linhas de papel (GLOCLIENTE, GLOFORNECEDOR, GLOFUNCIONARIO, GLOTRANSPORTADORA)
    /// com os indicadores da entidade. Papel marcado e inexistente: cria. Papel desmarcado e
    /// existente: exclui. Papel marcado e já existente: não regrava — a tela da entidade não
    /// envia os dados do papel, e regravar zerava a linha (spec_fentidade_lookup EL-01).
    /// O Cliente grava os campos da aba e as linhas da filial e da empresa (spec_entidade_cliente_parte1 CL-D2).
    /// </summary>
    internal async Task<List<ValidationError>> ProcessarPapeisAsync(int id, SalvarEntidadeDto dto, bool isNew, CancellationToken cancellationToken)
    {
        var erros = await _serviceProvider.GetRequiredService<EntidadeClienteService>()
            .SincronizarAsync(id, dto.IsCliente, dto.Cliente, cancellationToken);
        if (erros.Count > 0)
            return erros;

        // spec_entidade_representante RP-D2
        erros = await _serviceProvider.GetRequiredService<EntidadeRepresentanteService>()
            .SincronizarAsync(id, dto.IsRepresentante, dto.Representante, cancellationToken);
        if (erros.Count > 0)
            return erros;

        // spec_entidade_prospecto_outro_contador PC-D2
        var papeis = _serviceProvider.GetRequiredService<EntidadePapeisSimplesService>();
        erros = await papeis.SincronizarProspectoAsync(id, dto.IsProspecto, dto.Prospecto, cancellationToken);
        if (erros.Count > 0)
            return erros;
        erros = await papeis.SincronizarOutroAsync(id, dto.IsOutro, dto.Outro, cancellationToken);
        if (erros.Count > 0)
            return erros;
        erros = await papeis.SincronizarContadorAsync(id, dto.IsContador, dto.Contador, cancellationToken);
        if (erros.Count > 0)
            return erros;
        // spec_entidade_intermediador_agencia IA-D2
        erros = await papeis.SincronizarIntermediadorAsync(id, dto.IsIntermediador, dto.Intermediador, cancellationToken);
        if (erros.Count > 0)
            return erros;
        erros = await papeis.SincronizarAgenciaAsync(id, dto.IsAgencia, dto.Agencia, cancellationToken);
        if (erros.Count > 0)
            return erros;

        // spec_entidade_fornecedor_parte1 FN-D2
        erros = await _serviceProvider.GetRequiredService<EntidadeFornecedorService>()
            .SincronizarAsync(id, dto.IsFornecedor, dto.Fornecedor, cancellationToken);
        if (erros.Count > 0)
            return erros;

        await SincronizarPapelAsync<IFuncionarioRepository, IFuncionarioService, Funcionario>(
            dto.IsFuncionario, id,
            (r, ct) => r.GetByIdAsync(id, ct),
            (s, ct) => s.CriarAsync(new CriarFuncionarioDto { IdEntidade = id, Ativo = true }, ct),
            (s, ct) => s.ExcluirAsync(id, ct),
            cancellationToken);

        await SincronizarPapelAsync<ITransportadoraRepository, ITransportadoraService, Transportadora>(
            dto.IsTransportadora, id,
            (r, ct) => r.GetByIdAsync(id, ct),
            (s, ct) => s.CriarAsync(new CriarTransportadoraDto { IdEntidade = id, Ativo = true }, ct),
            (s, ct) => s.ExcluirAsync(id, ct),
            cancellationToken);
        return erros;
    }

    private async Task SincronizarPapelAsync<TRepo, TService, TPapel>(
        bool marcado, int id,
        Func<TRepo, CancellationToken, Task<TPapel?>> obter,
        Func<TService, CancellationToken, Task> criar,
        Func<TService, CancellationToken, Task> excluir,
        CancellationToken cancellationToken)
        where TRepo : notnull where TService : notnull where TPapel : class
    {
        var existente = await obter(_serviceProvider.GetRequiredService<TRepo>(), cancellationToken);
        if (marcado && existente == null)
            await criar(_serviceProvider.GetRequiredService<TService>(), cancellationToken);
        else if (!marcado && existente != null)
            await excluir(_serviceProvider.GetRequiredService<TService>(), cancellationToken);
    }
}

