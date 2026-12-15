using System.Globalization;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using AcheiMinhaFoto.Application.Pagamentos;
using Microsoft.Extensions.Options;

namespace AcheiMinhaFoto.Infrastructure.Pagamentos;

/// <summary>
/// Pix pelo Mercado Pago (sandbox ou produção, conforme o token). Ainda não foi exercitado contra o sandbox
/// real, que depende de credenciais do dono do projeto (ADR 20); os testes usam respostas simuladas.
/// </summary>
internal sealed class GatewayMercadoPago(HttpClient http, IOptions<MercadoPagoOptions> opcoes) : IGatewayDePagamento
{
    public const string NomeDoProvedor = "mercadopago";

    public string Nome => NomeDoProvedor;

    public async Task<CobrancaCriada> CriarCobrancaPixAsync(NovaCobranca cobranca, CancellationToken ct)
    {
        var corpo = new JsonObject
        {
            ["transaction_amount"] = cobranca.Valor,
            ["description"] = cobranca.Descricao,
            ["payment_method_id"] = "pix",
            ["payer"] = new JsonObject { ["email"] = cobranca.EmailComprador },
            ["external_reference"] = cobranca.PedidoId.ToString(),
            ["notification_url"] = opcoes.Value.UrlDeNotificacao,
            ["date_of_expiration"] = cobranca.ExpiraEm.ToString("yyyy-MM-dd'T'HH:mm:ss.fffzzz", CultureInfo.InvariantCulture),
        };
        using var pedido = new HttpRequestMessage(HttpMethod.Post, "v1/payments") { Content = JsonContent.Create(corpo) };
        // repetir a criação do mesmo pedido devolve a mesma cobrança, em vez de cobrar duas vezes
        pedido.Headers.Add("X-Idempotency-Key", cobranca.PedidoId.ToString());

        using var resposta = await http.SendAsync(pedido, ct);
        resposta.EnsureSuccessStatusCode();
        var json = await resposta.Content.ReadFromJsonAsync<JsonObject>(ct) ?? throw new InvalidOperationException("Resposta vazia do Mercado Pago.");

        var id = json["id"]?.ToString();
        var pix = json["point_of_interaction"]?["transaction_data"]?["qr_code"]?.GetValue<string>();
        if (string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(pix))
            throw new InvalidOperationException("O Mercado Pago não devolveu o código Pix.");
        return new CobrancaCriada(id, pix);
    }

    public async Task<SituacaoDaCobranca?> ConsultarAsync(string idNoProvedor, CancellationToken ct)
    {
        // o id vem de nós ou do corpo de um webhook: só dígitos, nunca um caminho
        if (idNoProvedor.Length is 0 or > 30 || !idNoProvedor.All(char.IsAsciiDigit))
            return null;

        using var resposta = await http.GetAsync($"v1/payments/{idNoProvedor}", ct);
        if (resposta.StatusCode == System.Net.HttpStatusCode.NotFound)
            return null;
        resposta.EnsureSuccessStatusCode();

        var json = await resposta.Content.ReadFromJsonAsync<JsonObject>(ct) ?? throw new InvalidOperationException("Resposta vazia do Mercado Pago.");
        var estado = json["status"]?.GetValue<string>() switch
        {
            "approved" => EstadoDaCobranca.Aprovada,
            "rejected" or "cancelled" or "refunded" or "charged_back" => EstadoDaCobranca.Recusada,
            _ => EstadoDaCobranca.Pendente,
        };
        var valor = json["transaction_amount"]?.GetValue<decimal>() ?? 0m;
        return new SituacaoDaCobranca(estado, valor);
    }

    /// <summary>
    /// Valida <c>x-signature</c> (<c>ts=...,v1=...</c>) com HMAC-SHA256 sobre
    /// <c>id:{data.id};request-id:{x-request-id};ts:{ts};</c>. O corpo não decide nada: só o id vem dele.
    /// </summary>
    public ResultadoDaNotificacao LerNotificacao(NotificacaoRecebida notificacao)
    {
        var assinatura = notificacao.Cabecalhos.GetValueOrDefault("x-signature");
        var idDaRequisicao = notificacao.Cabecalhos.GetValueOrDefault("x-request-id");
        var dataId = notificacao.Consulta.GetValueOrDefault("data.id");
        if (assinatura is null || idDaRequisicao is null || dataId is null || !TentarLer(assinatura, out var ts, out var v1))
            return new ResultadoDaNotificacao(false, null);

        // o identificador entra em minúsculas quando é alfanumérico, como na documentação do Mercado Pago
        var manifesto = $"id:{dataId.ToLowerInvariant()};request-id:{idDaRequisicao};ts:{ts};";
        var esperado = Convert.ToHexStringLower(
            HMACSHA256.HashData(Encoding.UTF8.GetBytes(opcoes.Value.SegredoDoWebhook), Encoding.UTF8.GetBytes(manifesto)));
        if (!CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(esperado), Encoding.ASCII.GetBytes(v1.ToLowerInvariant())))
            return new ResultadoDaNotificacao(false, null);

        var tipo = notificacao.Consulta.GetValueOrDefault("type") ?? TipoNoCorpo(notificacao.Corpo);
        return new ResultadoDaNotificacao(true, tipo == "payment" ? dataId : null);
    }

    private static bool TentarLer(string assinatura, out string ts, out string v1)
    {
        ts = v1 = "";
        foreach (var parte in assinatura.Split(','))
        {
            var par = parte.Split('=', 2);
            if (par.Length != 2)
                continue;
            switch (par[0].Trim())
            {
                case "ts": ts = par[1].Trim(); break;
                case "v1": v1 = par[1].Trim(); break;
            }
        }

        return ts.Length > 0 && v1.Length > 0;
    }

    private static string? TipoNoCorpo(string corpo)
    {
        try
        {
            using var json = JsonDocument.Parse(corpo);
            return json.RootElement.TryGetProperty("type", out var tipo) ? tipo.GetString() : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
