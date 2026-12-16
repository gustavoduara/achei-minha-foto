using System.Text.Json;
using AcheiMinhaFoto.Application.Comum;
using AcheiMinhaFoto.Application.Indexacao;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;

namespace AcheiMinhaFoto.Infrastructure.Mensageria;

/// <summary>Publica com confirmação do broker: só retorna depois que a mensagem está guardada.</summary>
public sealed class PublicadorDeIndexacao(ConexaoRabbitMq conexao, IOptions<RabbitMqOptions> opcoes) : IFilaDeIndexacao, IAsyncDisposable
{
    public const string CabecalhoDeTentativa = "x-tentativa";
    public const string CabecalhoDoMotivo = "x-motivo";

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private readonly SemaphoreSlim _trava = new(1, 1);
    private IChannel? _canal;

    public Task PublicarAsync(MensagemDeIndexacao mensagem, CancellationToken ct) =>
        PublicarAsync(TopologiaDeIndexacao.ChavePrincipal, mensagem, motivo: null, ct);

    /// <summary>Guarda a mensagem na fila de espera; quando o tempo vence, ela volta sozinha para a principal.</summary>
    public Task PublicarNaEsperaAsync(MensagemDeIndexacao mensagem, TimeSpan espera, CancellationToken ct) =>
        PublicarAsync(TopologiaDeIndexacao.ChaveDeEspera(espera), mensagem, motivo: null, ct);

    public Task PublicarNaFilaDeMortasAsync(MensagemDeIndexacao mensagem, string motivo, CancellationToken ct) =>
        PublicarAsync(TopologiaDeIndexacao.ChaveDeMortas, mensagem, motivo, ct);

    private async Task PublicarAsync(string chave, MensagemDeIndexacao mensagem, string? motivo, CancellationToken ct)
    {
        var propriedades = new BasicProperties
        {
            Persistent = true,
            ContentType = "application/json",
            Headers = new Dictionary<string, object?> { [CabecalhoDeTentativa] = mensagem.Tentativa },
        };
        // o mesmo identificador da requisição (ou da mensagem, numa retentativa) segue com a mensagem
        if (Correlacao.Atual is { } correlacao)
            propriedades.CorrelationId = correlacao;
        if (motivo is not null)
            propriedades.Headers[CabecalhoDoMotivo] = motivo.Length > 500 ? motivo[..500] : motivo;

        var corpo = JsonSerializer.SerializeToUtf8Bytes(new CorpoDaMensagem(mensagem.FotoId, mensagem.EventoId), Json);

        // um canal compartilhado com confirmações; a trava evita publicações concorrentes no mesmo canal
        await _trava.WaitAsync(ct);
        try
        {
            var canal = await ObterCanalAsync(ct);
            await canal.BasicPublishAsync(TopologiaDeIndexacao.Exchange, chave, mandatory: true, propriedades, corpo, ct);
        }
        catch
        {
            // um canal que falhou pode estar em estado ruim: o próximo uso abre outro
            await DescartarCanalAsync();
            throw;
        }
        finally
        {
            _trava.Release();
        }
    }

    public static MensagemDeIndexacao? Ler(ReadOnlyMemory<byte> corpo, IDictionary<string, object?>? cabecalhos)
    {
        try
        {
            var lido = JsonSerializer.Deserialize<CorpoDaMensagem>(corpo.Span, Json);
            if (lido is null || lido.FotoId == Guid.Empty || lido.EventoId == Guid.Empty)
                return null;
            var tentativa = cabecalhos is not null && cabecalhos.TryGetValue(CabecalhoDeTentativa, out var valor) && valor is int n && n >= 1 ? n : 1;
            return new MensagemDeIndexacao(lido.FotoId, lido.EventoId, tentativa);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private async Task<IChannel> ObterCanalAsync(CancellationToken ct)
    {
        if (_canal is { IsOpen: true })
            return _canal;

        await DescartarCanalAsync();
        var ligacao = await conexao.ObterAsync(ct);
        var canal = await ligacao.CreateChannelAsync(
            new CreateChannelOptions(publisherConfirmationsEnabled: true, publisherConfirmationTrackingEnabled: true),
            ct);
        await TopologiaDeIndexacao.DeclararAsync(canal, opcoes.Value.Politica(), ct);
        _canal = canal;
        return canal;
    }

    private async Task DescartarCanalAsync()
    {
        if (_canal is null)
            return;
        var canal = _canal;
        _canal = null;
        try
        {
            await canal.DisposeAsync();
        }
        catch (Exception)
        {
            // o canal já estava quebrado
        }
    }

    public async ValueTask DisposeAsync()
    {
        await DescartarCanalAsync();
        _trava.Dispose();
    }

    private sealed record CorpoDaMensagem(Guid FotoId, Guid EventoId);
}
