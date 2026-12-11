using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json.Serialization;
using AcheiMinhaFoto.Application.Indexacao;
using AcheiMinhaFoto.Domain.Comum;

namespace AcheiMinhaFoto.Infrastructure.Ia;

/// <summary>Cliente HTTP do serviço de IA. A imagem vai nos bytes da requisição (ADR 15).</summary>
public sealed class ClienteDeIa(HttpClient http) : IServicoDeIa
{
    public async Task<ResultadoDaIndexacao> IndexarAsync(
        Guid eventoId, Guid fotoId, byte[] imagem, string tipoConteudo, CancellationToken ct)
    {
        using var corpo = new MultipartFormDataContent
        {
            { new StringContent(eventoId.ToString()), "evento_id" },
            { new StringContent(fotoId.ToString()), "foto_id" },
        };
        var arquivo = new ByteArrayContent(imagem);
        arquivo.Headers.ContentType = MediaTypeHeaderValue.Parse(tipoConteudo);
        corpo.Add(arquivo, "imagem", $"{fotoId:N}");

        using var resposta = await EnviarAsync(() => http.PostAsync("v1/indexar", corpo, ct), ct);
        await ConferirAsync(resposta, ct);
        var resultado = await resposta.Content.ReadFromJsonAsync<RespostaDeIndexacao>(ct)
            ?? throw new FalhaTemporariaException("O serviço de IA devolveu uma resposta vazia.");
        return new ResultadoDaIndexacao(resultado.RostosDetectados, resultado.RostosIndexados);
    }

    public async Task ExcluirFotoAsync(Guid eventoId, Guid fotoId, CancellationToken ct)
    {
        using var resposta = await EnviarAsync(
            () => http.DeleteAsync($"v1/eventos/{eventoId}/fotos/{fotoId}/rostos", ct), ct);
        await ConferirAsync(resposta, ct);
    }

    public async Task<int> ExcluirEventoAsync(Guid eventoId, CancellationToken ct)
    {
        using var resposta = await EnviarAsync(() => http.DeleteAsync($"v1/eventos/{eventoId}/rostos", ct), ct);
        await ConferirAsync(resposta, ct);
        return await LerRemovidosAsync(resposta, ct);
    }

    public async Task<IReadOnlyList<FotoEncontrada>> BuscarAsync(Guid eventoId, byte[] selfie, CancellationToken ct)
    {
        using var corpo = CorpoComSelfie(selfie);
        corpo.Add(new StringContent(eventoId.ToString()), "evento_id");

        using var resposta = await EnviarAsync(() => http.PostAsync("v1/buscar", corpo, ct), ct);
        await ConferirSelfieAsync(resposta, ct);
        var busca = await resposta.Content.ReadFromJsonAsync<RespostaDeBusca>(ct)
            ?? throw new FalhaTemporariaException("O serviço de IA devolveu uma resposta vazia.");
        return busca.Fotos.Select(f => new FotoEncontrada(f.FotoId, f.Similaridade)).ToArray();
    }

    public async Task<int> ExcluirRostosDoTitularAsync(Guid eventoId, byte[] selfie, CancellationToken ct)
    {
        using var corpo = CorpoComSelfie(selfie);

        using var resposta = await EnviarAsync(
            () => http.PostAsync($"v1/eventos/{eventoId}/rostos/excluir-semelhantes", corpo, ct), ct);
        await ConferirSelfieAsync(resposta, ct);
        return await LerRemovidosAsync(resposta, ct);
    }

    private static MultipartFormDataContent CorpoComSelfie(byte[] selfie)
    {
        var corpo = new MultipartFormDataContent();
        var arquivo = new ByteArrayContent(selfie);
        // a IA decide pelo conteúdo; o tipo informado não importa
        arquivo.Headers.ContentType = MediaTypeHeaderValue.Parse("application/octet-stream");
        corpo.Add(arquivo, "selfie", "selfie");
        return corpo;
    }

    /// <summary>Uma selfie ruim é problema de quem a enviou, então a mensagem da IA chega até a pessoa.</summary>
    private static async Task ConferirSelfieAsync(HttpResponseMessage resposta, CancellationToken ct)
    {
        if (resposta.StatusCode is HttpStatusCode.BadRequest or HttpStatusCode.RequestEntityTooLarge
            or HttpStatusCode.UnsupportedMediaType or HttpStatusCode.UnprocessableEntity)
        {
            throw new RegraDeNegocioException(await LerMotivoAsync(resposta, ct));
        }

        await ConferirAsync(resposta, ct);
    }

    private static async Task<int> LerRemovidosAsync(HttpResponseMessage resposta, CancellationToken ct)
    {
        var exclusao = await resposta.Content.ReadFromJsonAsync<RespostaDeExclusao>(ct)
            ?? throw new FalhaTemporariaException("O serviço de IA devolveu uma resposta vazia.");
        return exclusao.RostosRemovidos;
    }

    private static async Task<HttpResponseMessage> EnviarAsync(Func<Task<HttpResponseMessage>> enviar, CancellationToken ct)
    {
        try
        {
            return await enviar();
        }
        catch (HttpRequestException erro)
        {
            throw new FalhaTemporariaException("Não foi possível falar com o serviço de IA.", erro);
        }
        catch (TaskCanceledException erro) when (!ct.IsCancellationRequested)
        {
            throw new FalhaTemporariaException("O serviço de IA não respondeu a tempo.", erro);
        }
    }

    private static async Task ConferirAsync(HttpResponseMessage resposta, CancellationToken ct)
    {
        if (resposta.IsSuccessStatusCode)
            return;

        // 4xx de validação: a imagem é o problema, repetir não resolve.
        // 401/403 (chave errada), 404/405 (rota) e 429 são de configuração ou de carga: passam com o tempo ou com conserto.
        if (resposta.StatusCode is HttpStatusCode.BadRequest or HttpStatusCode.RequestEntityTooLarge
            or HttpStatusCode.UnsupportedMediaType or HttpStatusCode.UnprocessableEntity)
        {
            throw new FalhaPermanenteException(await LerMotivoAsync(resposta, ct));
        }

        throw new FalhaTemporariaException($"O serviço de IA respondeu {(int)resposta.StatusCode}.");
    }

    private static async Task<string> LerMotivoAsync(HttpResponseMessage resposta, CancellationToken ct)
    {
        try
        {
            var problema = await resposta.Content.ReadFromJsonAsync<Problema>(ct);
            if (!string.IsNullOrWhiteSpace(problema?.Titulo))
                return problema.Titulo;
        }
        catch (Exception erro) when (erro is System.Text.Json.JsonException or NotSupportedException)
        {
            // corpo que não é JSON: cai na mensagem padrão
        }

        return $"O serviço de IA recusou a imagem ({(int)resposta.StatusCode}).";
    }

    private sealed record RespostaDeIndexacao(
        [property: JsonPropertyName("rostos_detectados")] int RostosDetectados,
        [property: JsonPropertyName("rostos_indexados")] int RostosIndexados);

    private sealed record RespostaDeExclusao([property: JsonPropertyName("rostos_removidos")] int RostosRemovidos);

    private sealed record RespostaDeBusca([property: JsonPropertyName("fotos")] List<RespostaDeFoto> Fotos);

    private sealed record RespostaDeFoto(
        [property: JsonPropertyName("foto_id")] Guid FotoId,
        [property: JsonPropertyName("similaridade")] double Similaridade);

    private sealed record Problema([property: JsonPropertyName("title")] string? Titulo);
}
