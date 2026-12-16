using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using AcheiMinhaFoto.Application.Abstracoes;
using AcheiMinhaFoto.Application.Eventos;
using AcheiMinhaFoto.Application.Fotos;
using AcheiMinhaFoto.Application.Lgpd;
using AcheiMinhaFoto.Application.Pedidos;
using AcheiMinhaFoto.Domain.Fotos;
using AcheiMinhaFoto.Domain.Pedidos;
using AcheiMinhaFoto.Infrastructure.Persistencia;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SkiaSharp;

namespace AcheiMinhaFoto.IntegrationTests;

[Collection(ApiCollection.Nome)]
public class PagamentoTests(ApiFactory api)
{
    private const string CabecalhoPedido = "X-Pedido";
    private const string Email = "ana@exemplo.com";
    private static readonly TimeSpan Limite = TimeSpan.FromSeconds(30);

    private sealed record Cenario(HttpClient Fotografo, EventoResponse Evento, IReadOnlyList<Guid> Fotos);

    private static byte[] Jpeg()
    {
        using var superficie = SKSurface.Create(new SKImageInfo(500, 400));
        superficie.Canvas.Clear(SKColors.Tomato);
        using var imagem = superficie.Snapshot();
        using var dados = imagem.Encode(SKEncodedImageFormat.Jpeg, 85);
        return dados.ToArray();
    }

    /// <summary>Evento publicado a R$ 9,00 a foto, com fotos já indexadas.</summary>
    private async Task<Cenario> EventoComFotosAsync(int fotos = 2, HttpClient? fotografo = null)
    {
        var http = fotografo ?? api.CreateClient();
        if (fotografo is null)
            http.Autenticar(await http.CadastrarAsync());
        var criado = await http.PostAsJsonAsync("/api/eventos", new EventoRequest("Triatlo", new DateOnly(2026, 12, 5), 9m), Cliente.Json);
        var evento = await criado.LerAsync<EventoResponse>();

        var ids = new List<Guid>();
        for (var i = 0; i < fotos; i++)
        {
            var form = new MultipartFormDataContent();
            var conteudo = new ByteArrayContent(Jpeg());
            conteudo.Headers.ContentType = new MediaTypeHeaderValue("image/jpeg");
            form.Add(conteudo, "arquivos", $"chegada-{i}.jpg");
            var envio = await (await http.PostAsync($"/api/eventos/{evento.Id}/fotos", form)).LerAsync<EnvioResponse>();
            ids.Add(envio.Aceitas.Single().Id);
        }

        foreach (var id in ids)
            await AguardarIndexadaAsync(http, evento.Id, id);
        (await http.PostAsync($"/api/eventos/{evento.Id}/publicar", null)).EnsureSuccessStatusCode();
        return new Cenario(http, evento, ids);
    }

    private static async Task AguardarIndexadaAsync(HttpClient http, Guid eventoId, Guid fotoId)
    {
        using var prazo = new CancellationTokenSource(Limite);
        while (!prazo.IsCancellationRequested)
        {
            var lista = await (await http.GetAsync($"/api/eventos/{eventoId}/fotos")).LerAsync<Pagina<FotoResponse>>();
            if (lista.Itens.Single(f => f.Id == fotoId).Status == StatusFoto.Indexada)
                return;
            await Task.Delay(150);
        }

        throw new TimeoutException("A foto não foi indexada.");
    }

    private static async Task<string> ConsentirAsync(HttpClient anonimo, string codigo) =>
        (await (await anonimo.PostAsync($"/api/publico/eventos/{codigo}/consentimentos", null)).LerAsync<ConsentimentoResponse>()).Comprovante;

    private static Task<HttpResponseMessage> CriarPedidoAsync(HttpClient http, string codigo, string? comprovante, IEnumerable<Guid> fotos)
    {
        var pedido = new HttpRequestMessage(HttpMethod.Post, $"/api/publico/eventos/{codigo}/pedidos")
        {
            Content = JsonContent.Create(new NovoPedidoRequest([.. fotos], Email), options: Cliente.Json),
        };
        if (comprovante is not null)
            pedido.Headers.Add("X-Consentimento", comprovante);
        return http.SendAsync(pedido);
    }

    private static Task<HttpResponseMessage> Pedido(HttpClient http, HttpMethod metodo, Guid id, string? token, string sufixo = "")
    {
        var pedido = new HttpRequestMessage(metodo, $"/api/publico/pedidos/{id}{sufixo}");
        if (token is not null)
            pedido.Headers.Add(CabecalhoPedido, token);
        return http.SendAsync(pedido);
    }

    private async Task<(HttpClient Convidado, Cenario Cenario, PedidoCriadoResponse Pedido)> CompradoAsync(int fotos = 2)
    {
        var cenario = await EventoComFotosAsync();
        var convidado = api.CreateClient();
        var comprovante = await ConsentirAsync(convidado, cenario.Evento.CodigoAcesso);
        var resposta = await CriarPedidoAsync(convidado, cenario.Evento.CodigoAcesso, comprovante, cenario.Fotos.Take(fotos));
        Assert.Equal(HttpStatusCode.Created, resposta.StatusCode);
        return (convidado, cenario, await resposta.LerAsync<PedidoCriadoResponse>());
    }

    [Fact]
    public async Task Pix_abandonado_e_cancelado_depois_de_vencer_e_deixa_de_travar_a_foto()
    {
        var (_, cenario, criado) = await CompradoAsync(fotos: 1);
        var rota = $"/api/eventos/{cenario.Evento.Id}/fotos/{cenario.Fotos[0]}";
        Assert.Equal(HttpStatusCode.Conflict, (await cenario.Fotografo.DeleteAsync(rota)).StatusCode);

        await using (var escopo = api.Services.CreateAsyncScope())
        {
            var db = escopo.ServiceProvider.GetRequiredService<AppDbContext>();
            await db.Set<Pedido>().Where(p => p.Id == criado.Pedido.Id)
                .ExecuteUpdateAsync(p => p.SetProperty(x => x.ExpiraEm, DateTimeOffset.UtcNow.AddHours(-1)));
            await escopo.ServiceProvider.GetRequiredService<PedidosVencidosService>().ExecutarAsync(CancellationToken.None);
        }

        Assert.Equal(HttpStatusCode.NoContent, (await cenario.Fotografo.DeleteAsync(rota)).StatusCode);
    }

    private static HttpRequestMessage Webhook(string provedor, string corpo, string? assinatura)
    {
        var pedido = new HttpRequestMessage(HttpMethod.Post, $"/api/webhooks/pagamentos/{provedor}")
        {
            Content = new StringContent(corpo, Encoding.UTF8, "application/json"),
        };
        if (assinatura is not null)
            pedido.Headers.Add("X-Assinatura", assinatura);
        return pedido;
    }

    private static string Assinar(string corpo, string segredo = ApiFactory.SegredoDoWebhook) =>
        "sha256=" + Convert.ToHexStringLower(HMACSHA256.HashData(Encoding.UTF8.GetBytes(segredo), Encoding.UTF8.GetBytes(corpo)));

    private async Task<string> CobrancaDoPedidoAsync(Guid pedidoId)
    {
        await using var escopo = api.Services.CreateAsyncScope();
        var db = escopo.ServiceProvider.GetRequiredService<AppDbContext>();
        return (await db.Set<Pedido>().AsNoTracking().SingleAsync(p => p.Id == pedidoId)).CobrancaId!;
    }

    private static string AvisoDePagamento(string cobranca) => $$"""{"tipo":"pagamento","id":"{{cobranca}}"}""";

    [Fact]
    public async Task Fluxo_completo_do_pedido_ate_o_download_depois_de_pago()
    {
        var (convidado, cenario, criado) = await CompradoAsync();

        Assert.Equal(18m, criado.Pedido.Total);
        Assert.Equal(StatusPedido.AguardandoPagamento, criado.Pedido.Status);
        Assert.True(criado.Pedido.Simulado);
        Assert.StartsWith("PIX-SIMULADO-", criado.Pedido.PixCopiaECola);
        Assert.All(criado.Pedido.Itens, i => Assert.Null(i.UrlDownload));

        // sem o token, com token de outro pedido ou lixo: tudo 403
        foreach (var token in new string?[] { null, "lixo", $"{criado.Pedido.Id:N}.{new string('A', 43)}" })
            Assert.Equal(HttpStatusCode.Forbidden, (await Pedido(convidado, HttpMethod.Get, criado.Pedido.Id, token)).StatusCode);

        var consulta = await Pedido(convidado, HttpMethod.Get, criado.Pedido.Id, criado.Token);
        Assert.Equal(HttpStatusCode.OK, consulta.StatusCode);
        Assert.Equal("no-store", consulta.Headers.CacheControl?.ToString());
        Assert.Equal(StatusPedido.AguardandoPagamento, (await consulta.LerAsync<PedidoResponse>()).Status);

        var simulada = await Pedido(convidado, HttpMethod.Post, criado.Pedido.Id, criado.Token, "/simulacao");
        var pago = await simulada.LerAsync<PedidoResponse>();
        Assert.Equal(StatusPedido.Pago, pago.Status);
        Assert.Null(pago.PixCopiaECola);
        Assert.All(pago.Itens, i => Assert.NotNull(i.UrlDownload));

        // o link baixa o arquivo original, com nome para salvar
        using var externo = new HttpClient();
        var arquivo = await externo.GetAsync(pago.Itens[0].UrlDownload);
        Assert.Equal(HttpStatusCode.OK, arquivo.StatusCode);
        Assert.Equal("image/jpeg", arquivo.Content.Headers.ContentType?.MediaType);
        Assert.NotNull(arquivo.Content.Headers.ContentDisposition?.FileName ?? arquivo.Content.Headers.ContentDisposition?.FileNameStar);
        Assert.NotEmpty(await arquivo.Content.ReadAsByteArrayAsync());
        _ = cenario;
    }

    [Fact]
    public async Task Webhook_so_vale_com_assinatura_e_so_libera_o_que_o_provedor_confirma()
    {
        var (convidado, _, criado) = await CompradoAsync();
        var aviso = AvisoDePagamento(await CobrancaDoPedidoAsync(criado.Pedido.Id));

        // sem assinatura, assinatura de outro segredo, corpo adulterado depois de assinar
        Assert.Equal(HttpStatusCode.Unauthorized, (await convidado.SendAsync(Webhook("simulado", aviso, null))).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await convidado.SendAsync(Webhook("simulado", aviso, Assinar(aviso, "outro-segredo-qualquer-com-mais-de-32-caracteres")))).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await convidado.SendAsync(Webhook("simulado", aviso + " ", Assinar(aviso)))).StatusCode);

        // assinatura certa, mas o pagamento não foi feito no provedor: é aceito e nada é liberado
        Assert.Equal(HttpStatusCode.OK, (await convidado.SendAsync(Webhook("simulado", aviso, Assinar(aviso)))).StatusCode);
        var pendente = await (await Pedido(convidado, HttpMethod.Get, criado.Pedido.Id, criado.Token)).LerAsync<PedidoResponse>();
        Assert.Equal(StatusPedido.AguardandoPagamento, pendente.Status);
        Assert.All(pendente.Itens, i => Assert.Null(i.UrlDownload));
    }

    [Fact]
    public async Task Webhook_repetido_e_de_pagamento_desconhecido_respondem_200_sem_alterar_nada()
    {
        var (convidado, _, criado) = await CompradoAsync();
        var aviso = AvisoDePagamento(await CobrancaDoPedidoAsync(criado.Pedido.Id));
        var pago = await (await Pedido(convidado, HttpMethod.Post, criado.Pedido.Id, criado.Token, "/simulacao")).LerAsync<PedidoResponse>();

        for (var i = 0; i < 3; i++)
            Assert.Equal(HttpStatusCode.OK, (await convidado.SendAsync(Webhook("simulado", aviso, Assinar(aviso)))).StatusCode);
        var desconhecido = AvisoDePagamento("sim_" + Guid.NewGuid().ToString("N"));
        Assert.Equal(HttpStatusCode.OK, (await convidado.SendAsync(Webhook("simulado", desconhecido, Assinar(desconhecido)))).StatusCode);
        var outroTipo = """{"tipo":"outra-coisa","id":"x"}""";
        Assert.Equal(HttpStatusCode.OK, (await convidado.SendAsync(Webhook("simulado", outroTipo, Assinar(outroTipo)))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await convidado.SendAsync(Webhook("simulado", "isto nao e json", Assinar("isto nao e json")))).StatusCode);

        var depois = await (await Pedido(convidado, HttpMethod.Get, criado.Pedido.Id, criado.Token)).LerAsync<PedidoResponse>();
        Assert.Equal(StatusPedido.Pago, depois.Status);
        // o banco guarda microssegundos; a data não pode andar nem um instante além disso
        Assert.Equal(pago.PagoEm!.Value, depois.PagoEm!.Value, TimeSpan.FromMilliseconds(1));
    }

    [Theory]
    [InlineData("application/json")]
    [InlineData("application/x-www-form-urlencoded")]
    [InlineData("text/plain")]
    public async Task Webhook_confere_a_assinatura_sobre_o_corpo_cru_seja_qual_for_o_tipo_de_conteudo(string tipo)
    {
        var corpo = AvisoDePagamento("sim_" + Guid.NewGuid().ToString("N"));
        var http = api.CreateClient();

        HttpRequestMessage Montar(string assinatura)
        {
            var pedido = new HttpRequestMessage(HttpMethod.Post, "/api/webhooks/pagamentos/simulado")
            {
                Content = new StringContent(corpo, Encoding.UTF8, tipo),
            };
            pedido.Headers.Add("X-Assinatura", assinatura);
            return pedido;
        }

        // assinatura certa: o corpo chegou inteiro (senão seria 401); pagamento desconhecido responde 200
        Assert.Equal(HttpStatusCode.OK, (await http.SendAsync(Montar(Assinar(corpo)))).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await http.SendAsync(Montar(Assinar(corpo + " ")))).StatusCode);
    }

    [Fact]
    public async Task Webhook_de_outro_provedor_e_404()
    {
        var resposta = await api.CreateClient().SendAsync(Webhook("mercadopago", "{}", null));

        Assert.Equal(HttpStatusCode.NotFound, resposta.StatusCode);
    }

    [Fact]
    public async Task Valor_pago_diferente_do_total_nao_libera_o_pedido()
    {
        var (convidado, _, criado) = await CompradoAsync();
        await using (var escopo = api.Services.CreateAsyncScope())
        {
            var db = escopo.ServiceProvider.GetRequiredService<AppDbContext>();
            await db.Database.ExecuteSqlRawAsync("UPDATE cobrancas_simuladas SET valor = valor - 1 WHERE pedido_id = {0}", criado.Pedido.Id);
        }

        // o pedido_id da cobrança simulada é o do pedido; se o SQL não casou, o teste falharia aqui
        var resposta = await Pedido(convidado, HttpMethod.Post, criado.Pedido.Id, criado.Token, "/simulacao");

        var pedido = await resposta.LerAsync<PedidoResponse>();
        Assert.Equal(StatusPedido.AguardandoPagamento, pedido.Status);
        Assert.All(pedido.Itens, i => Assert.Null(i.UrlDownload));
    }

    [Fact]
    public async Task Sem_consentimento_ou_com_foto_de_outro_evento_nao_cria_pedido()
    {
        var cenario = await EventoComFotosAsync();
        var outro = await EventoComFotosAsync(fotos: 1);
        var convidado = api.CreateClient();
        var comprovante = await ConsentirAsync(convidado, cenario.Evento.CodigoAcesso);

        foreach (var invalido in new string?[] { null, "lixo" })
            Assert.Equal(HttpStatusCode.Forbidden, (await CriarPedidoAsync(convidado, cenario.Evento.CodigoAcesso, invalido, cenario.Fotos)).StatusCode);
        // comprovante de outro evento
        var doOutro = await ConsentirAsync(convidado, outro.Evento.CodigoAcesso);
        Assert.Equal(HttpStatusCode.Forbidden, (await CriarPedidoAsync(convidado, cenario.Evento.CodigoAcesso, doOutro, cenario.Fotos)).StatusCode);
        // foto de outro evento no pedido
        Assert.Equal(HttpStatusCode.UnprocessableEntity,
            (await CriarPedidoAsync(convidado, cenario.Evento.CodigoAcesso, comprovante, [cenario.Fotos[0], outro.Fotos[0]])).StatusCode);
        // pedido vazio e e-mail inválido
        Assert.Equal(HttpStatusCode.BadRequest, (await CriarPedidoAsync(convidado, cenario.Evento.CodigoAcesso, comprovante, [])).StatusCode);
        var semEmail = new HttpRequestMessage(HttpMethod.Post, $"/api/publico/eventos/{cenario.Evento.CodigoAcesso}/pedidos")
        {
            Content = JsonContent.Create(new NovoPedidoRequest([.. cenario.Fotos], "isto-nao-e-email"), options: Cliente.Json),
        };
        semEmail.Headers.Add("X-Consentimento", comprovante);
        Assert.Equal(HttpStatusCode.BadRequest, (await convidado.SendAsync(semEmail)).StatusCode);
    }

    [Fact]
    public async Task Foto_vendida_nao_pode_ser_apagada_pelo_fotografo()
    {
        var (_, cenario, criado) = await CompradoAsync(fotos: 1);
        _ = criado;

        var apagar = await cenario.Fotografo.DeleteAsync($"/api/eventos/{cenario.Evento.Id}/fotos/{cenario.Fotos[0]}");

        Assert.Equal(HttpStatusCode.Conflict, apagar.StatusCode);
    }

    [Fact]
    public async Task Relatorio_de_vendas_mostra_so_pedidos_pagos_do_proprio_fotografo_com_email_mascarado()
    {
        var (convidado, cenario, criado) = await CompradoAsync();
        var naoPago = await CriarPedidoAsync(
            convidado, cenario.Evento.CodigoAcesso, await ConsentirAsync(convidado, cenario.Evento.CodigoAcesso), cenario.Fotos.Take(1));
        Assert.Equal(HttpStatusCode.Created, naoPago.StatusCode);
        await Pedido(convidado, HttpMethod.Post, criado.Pedido.Id, criado.Token, "/simulacao");

        var vendas = await (await cenario.Fotografo.GetAsync("/api/vendas")).LerAsync<VendasResponse>();

        Assert.Equal(new TotaisDeVendasResponse(1, 2, 18m), vendas.Totais);
        var evento = Assert.Single(vendas.PorEvento);
        Assert.Equal(cenario.Evento.Id, evento.EventoId);
        var venda = Assert.Single(vendas.Pedidos.Itens);
        Assert.Equal(criado.Pedido.Id, venda.PedidoId);
        Assert.Equal("a***@exemplo.com", venda.Comprador);
        Assert.DoesNotContain("ana@", await (await cenario.Fotografo.GetAsync("/api/vendas")).Content.ReadAsStringAsync());

        // outro fotógrafo não enxerga nada; sem login, 401
        var outro = api.CreateClient();
        outro.Autenticar(await outro.CadastrarAsync());
        var vazio = await (await outro.GetAsync("/api/vendas")).LerAsync<VendasResponse>();
        Assert.Equal(new TotaisDeVendasResponse(0, 0, 0m), vazio.Totais);
        Assert.Empty(vazio.Pedidos.Itens);
        Assert.Equal(HttpStatusCode.Unauthorized, (await api.CreateClient().GetAsync("/api/vendas")).StatusCode);
    }
}
