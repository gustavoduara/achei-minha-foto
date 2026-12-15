using System.Net;
using System.Security.Cryptography;
using System.Text;
using AcheiMinhaFoto.Application.Pagamentos;
using AcheiMinhaFoto.Infrastructure.Pagamentos;
using Microsoft.Extensions.Options;

namespace AcheiMinhaFoto.UnitTests.Infrastructure;

public class GatewayMercadoPagoTests
{
    private static readonly CancellationToken Ct = CancellationToken.None;
    private const string Segredo = "segredo-do-webhook-de-teste-123456";

    private sealed class Manipulador(Func<HttpRequestMessage, HttpResponseMessage> responder) : HttpMessageHandler
    {
        public List<(HttpMethod Metodo, string Caminho, string Corpo, HttpRequestMessage Pedido)> Pedidos { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage pedido, CancellationToken ct)
        {
            var corpo = pedido.Content is null ? "" : await pedido.Content.ReadAsStringAsync(ct);
            Pedidos.Add((pedido.Method, pedido.RequestUri!.AbsolutePath, corpo, pedido));
            return responder(pedido);
        }
    }

    private static HttpResponseMessage Json(HttpStatusCode codigo, string json) =>
        new(codigo) { Content = new StringContent(json, Encoding.UTF8, "application/json") };

    private static (GatewayMercadoPago Gateway, Manipulador Manipulador) Criar(Func<HttpRequestMessage, HttpResponseMessage>? responder = null)
    {
        var manipulador = new Manipulador(responder ?? (_ => Json(HttpStatusCode.OK, "{}")));
        var opcoes = Options.Create(new MercadoPagoOptions
        {
            TokenDeAcesso = "TEST-token-de-teste",
            SegredoDoWebhook = Segredo,
            UrlDeNotificacao = "https://exemplo.test/api/webhooks/pagamentos/mercadopago",
        });
        return (new GatewayMercadoPago(new HttpClient(manipulador) { BaseAddress = new Uri("https://mp.test/") }, opcoes), manipulador);
    }

    private static string Assinar(string dataId, string idDaRequisicao, string ts, string segredo = Segredo) =>
        Convert.ToHexStringLower(HMACSHA256.HashData(
            Encoding.UTF8.GetBytes(segredo), Encoding.UTF8.GetBytes($"id:{dataId};request-id:{idDaRequisicao};ts:{ts};")));

    private static NotificacaoRecebida Notificacao(string dataId, string assinatura, string ts = "1700000000", string tipo = "payment") =>
        new(
            """{"action":"payment.updated"}""",
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["x-signature"] = $"ts={ts},v1={assinatura}",
                ["x-request-id"] = "req-1",
            },
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { ["data.id"] = dataId, ["type"] = tipo });

    [Fact]
    public async Task Cria_a_cobranca_com_chave_de_idempotencia_e_le_o_codigo_pix()
    {
        var (gateway, manipulador) = Criar(_ => Json(HttpStatusCode.Created,
            """{"id":123456,"status":"pending","point_of_interaction":{"transaction_data":{"qr_code":"000201abc"}}}"""));
        var pedidoId = Guid.NewGuid();

        var criada = await gateway.CriarCobrancaPixAsync(
            new NovaCobranca(pedidoId, 25.50m, "Fotos - Corrida", "ana@exemplo.com", new DateTimeOffset(2026, 12, 4, 12, 30, 0, TimeSpan.Zero)), Ct);

        Assert.Equal("123456", criada.IdNoProvedor);
        Assert.Equal("000201abc", criada.PixCopiaECola);
        var (metodo, caminho, corpo, pedido) = Assert.Single(manipulador.Pedidos);
        Assert.Equal(HttpMethod.Post, metodo);
        Assert.Equal("/v1/payments", caminho);
        Assert.Equal(pedidoId.ToString(), pedido.Headers.GetValues("X-Idempotency-Key").Single());
        Assert.Contains("\"transaction_amount\":25.50", corpo);
        Assert.Contains("\"payment_method_id\":\"pix\"", corpo);
        Assert.Contains("api/webhooks/pagamentos/mercadopago", corpo);
    }

    [Fact]
    public async Task Resposta_sem_codigo_pix_e_erro()
    {
        var (gateway, _) = Criar(_ => Json(HttpStatusCode.Created, """{"id":1,"status":"pending"}"""));

        await Assert.ThrowsAsync<InvalidOperationException>(() => gateway.CriarCobrancaPixAsync(
            new NovaCobranca(Guid.NewGuid(), 10m, "x", "a@b.com", DateTimeOffset.UtcNow), Ct));
    }

    [Fact]
    public async Task Erro_do_provedor_ao_criar_sobe_como_excecao()
    {
        var (gateway, _) = Criar(_ => Json(HttpStatusCode.BadGateway, "{}"));

        await Assert.ThrowsAsync<HttpRequestException>(() => gateway.CriarCobrancaPixAsync(
            new NovaCobranca(Guid.NewGuid(), 10m, "x", "a@b.com", DateTimeOffset.UtcNow), Ct));
    }

    [Theory]
    [InlineData("approved", EstadoDaCobranca.Aprovada)]
    [InlineData("pending", EstadoDaCobranca.Pendente)]
    [InlineData("in_process", EstadoDaCobranca.Pendente)]
    [InlineData("rejected", EstadoDaCobranca.Recusada)]
    [InlineData("cancelled", EstadoDaCobranca.Recusada)]
    [InlineData("refunded", EstadoDaCobranca.Recusada)]
    public async Task Traduz_o_status_e_le_o_valor_pago(string status, EstadoDaCobranca esperado)
    {
        var (gateway, manipulador) = Criar(_ => Json(HttpStatusCode.OK, $$"""{"id":99,"status":"{{status}}","transaction_amount":12.5}"""));

        var situacao = await gateway.ConsultarAsync("99", Ct);

        Assert.Equal(new SituacaoDaCobranca(esperado, 12.5m), situacao);
        Assert.Equal("/v1/payments/99", Assert.Single(manipulador.Pedidos).Caminho);
    }

    [Fact]
    public async Task Cobranca_desconhecida_devolve_nulo()
    {
        var (gateway, _) = Criar(_ => Json(HttpStatusCode.NotFound, "{}"));

        Assert.Null(await gateway.ConsultarAsync("99", Ct));
    }

    [Theory]
    [InlineData("")]
    [InlineData("../../x")]
    [InlineData("12 3")]
    [InlineData("1234567890123456789012345678901")]
    public async Task Id_que_nao_e_numerico_nem_chega_a_ir_ao_provedor(string id)
    {
        var (gateway, manipulador) = Criar();

        Assert.Null(await gateway.ConsultarAsync(id, Ct));
        Assert.Empty(manipulador.Pedidos);
    }

    [Fact]
    public void Assinatura_correta_e_aceita_e_informa_o_pagamento()
    {
        var (gateway, _) = Criar();

        var lida = gateway.LerNotificacao(Notificacao("123", Assinar("123", "req-1", "1700000000")));

        Assert.Equal(new ResultadoDaNotificacao(true, "123"), lida);
    }

    [Fact]
    public void Outro_tipo_de_notificacao_e_autentico_mas_nao_aponta_pagamento()
    {
        var (gateway, _) = Criar();

        var lida = gateway.LerNotificacao(Notificacao("123", Assinar("123", "req-1", "1700000000"), tipo: "merchant_order"));

        Assert.Equal(new ResultadoDaNotificacao(true, null), lida);
    }

    [Fact]
    public void Assinatura_forjada_adulterada_ou_com_outro_segredo_e_recusada()
    {
        var (gateway, _) = Criar();

        // assinou com outro segredo
        Assert.False(gateway.LerNotificacao(Notificacao("123", Assinar("123", "req-1", "1700000000", "outro-segredo-qualquer-123456"))).Autentica);
        // trocou o id do pagamento depois de assinar
        Assert.False(gateway.LerNotificacao(Notificacao("124", Assinar("123", "req-1", "1700000000"))).Autentica);
        // trocou a data
        Assert.False(gateway.LerNotificacao(Notificacao("123", Assinar("123", "req-1", "1700000000"), ts: "1700000001")).Autentica);
        Assert.False(gateway.LerNotificacao(Notificacao("123", "")).Autentica);
        Assert.False(gateway.LerNotificacao(Notificacao("123", "zzzz")).Autentica);
    }

    [Fact]
    public void Faltando_cabecalho_ou_id_e_recusada()
    {
        var (gateway, _) = Criar();
        var vazia = new NotificacaoRecebida("{}", new Dictionary<string, string>(), new Dictionary<string, string>());
        var semId = Notificacao("123", Assinar("123", "req-1", "1700000000")) with { Consulta = new Dictionary<string, string>() };
        var semRequisicao = Notificacao("123", Assinar("123", "req-1", "1700000000")) with
        {
            Cabecalhos = new Dictionary<string, string> { ["x-signature"] = "ts=1,v1=abc" },
        };

        Assert.False(gateway.LerNotificacao(vazia).Autentica);
        Assert.False(gateway.LerNotificacao(semId).Autentica);
        Assert.False(gateway.LerNotificacao(semRequisicao).Autentica);
    }
}
