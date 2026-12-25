using Versatus.Framework.Sequences;
using Versatus.Framework.Validation;
using Versatus.GestaoFinanceira.Application.Bases;
using Versatus.GestaoFinanceira.Application.Ports;
using Versatus.GestaoFinanceira.Domain.Documentos;
using Versatus.GestaoFinanceira.Domain.Repositories;

namespace Versatus.GestaoFinanceira.Tests.E4;

/// <summary>Calendário em memória: só as datas informadas são feriado.</summary>
internal sealed class CalendarioFalso : ICalendarioConsulta
{
    public HashSet<DateTime> Feriados { get; } = [];
    public List<DateTime> Consultas { get; } = [];

    public Task<bool> EhFeriadoAsync(DateTime data, CancellationToken cancellationToken = default)
    {
        Consultas.Add(data);
        return Task.FromResult(Feriados.Contains(data.Date));
    }
}

/// <summary>Gerador sequencial em memória: contador por nome, a partir de <see cref="Inicio"/>.</summary>
internal sealed class SequencialFalso : IGeradorSequencial
{
    private readonly Dictionary<string, int> _ultimos = [];
    public int Inicio { get; init; } = 1000;
    public List<string> Pedidos { get; } = [];

    public Task<int> ProximoAsync(string nome, SequencialTipo tipo, CancellationToken cancellationToken = default)
    {
        Pedidos.Add(nome);
        var proximo = _ultimos.TryGetValue(nome, out var ultimo) ? ultimo + 1 : Inicio;
        _ultimos[nome] = proximo;
        return Task.FromResult(proximo);
    }

    public Task SetValorAsync(string nome, SequencialTipo tipo, int novoValor, CancellationToken cancellationToken = default)
    {
        _ultimos[nome] = novoValor;
        return Task.CompletedTask;
    }
}

/// <summary>Conversor que multiplica o valor por <see cref="Fator"/> (ou falha com <see cref="Erro"/>).</summary>
internal sealed class ConversorFalso : IConversorIndiceService
{
    public decimal Fator { get; set; } = 2m;
    public string? Erro { get; set; }
    public List<(int? Origem, int? Destino)> Chamadas { get; } = [];

    public Task<Result<ConversaoIndice>> ConverterAsync(int? idIndiceOrigem, int? idIndiceDestino, decimal valor, DateTime data,
        int decimais = 2, CancellationToken cancellationToken = default)
    {
        Chamadas.Add((idIndiceOrigem, idIndiceDestino));
        if (Erro is null && idIndiceOrigem == idIndiceDestino)   // CalcularConversao:43-49 — mesmo índice: valor inalterado
            return Task.FromResult(Result<ConversaoIndice>.Ok(new ConversaoIndice(valor, valor, 1m, 1m)));
        return Task.FromResult(Resultado(valor));
    }

    public Task<Result<ConversaoIndice>> ConverterParaPadraoAsync(int idIndiceEconomico, decimal valor, DateTime data,
        CancellationToken cancellationToken = default)
    {
        Chamadas.Add((idIndiceEconomico, null));
        return Task.FromResult(Resultado(valor));
    }

    private Result<ConversaoIndice> Resultado(decimal valor) => Erro is null
        ? Result<ConversaoIndice>.Ok(new ConversaoIndice(valor, valor * Fator, 1m, Fator))
        : Result<ConversaoIndice>.Fail(new ValidationError("Indice", Erro));
}

/// <summary>Porta de gravação que aceita tudo, ou recusa com a mensagem informada.</summary>
internal sealed class PortaGravacaoFalsa(string? recusa = null) : IRateioDocumentoPorta, IComissaoGravacaoPorta
{
    public Task<ValidationResult> ValidarGravacaoAsync(Documento documento, Documento? persistido, CancellationToken cancellationToken = default)
        => Resposta();

    public Task<ValidationResult> ValidarExclusaoAsync(Documento persistido, CancellationToken cancellationToken = default) => Resposta();

    public Task<ValidationResult> ValidarCancelamentoAsync(Documento persistido, CancellationToken cancellationToken = default) => Resposta();

    public Task<ValidationResult> ValidarManutencaoAsync(Documento persistido, CancellationToken cancellationToken = default) => Resposta();

    private Task<ValidationResult> Resposta()
        => Task.FromResult(recusa is null ? ValidationResult.Ok() : ValidationResult.Fail(new ValidationError("Documento", recusa)));
}
