using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using AcheiMinhaFoto.Application.Abstracoes;
using AcheiMinhaFoto.Application.Eventos;
using AcheiMinhaFoto.Application.Fotos;
using AcheiMinhaFoto.Application.Indexacao;
using AcheiMinhaFoto.Application.Lgpd;
using AcheiMinhaFoto.Domain.Auditoria;
using AcheiMinhaFoto.Domain.Comum;
using AcheiMinhaFoto.Domain.Consentimentos;
using AcheiMinhaFoto.Domain.Fotos;
using AcheiMinhaFoto.Infrastructure.Persistencia;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.AspNetCore.Hosting;
using SkiaSharp;

namespace AcheiMinhaFoto.IntegrationTests;

[Collection(ApiCollection.Nome)]
public class LgpdTests(ApiFactory api)
{
    private const string Consentimento = "X-Consentimento";
    private static readonly TimeSpan Limite = TimeSpan.FromSeconds(30);

    private static byte[] Jpeg()
    {
        using var superficie = SKSurface.Create(new SKImageInfo(500, 400));
        superficie.Canvas.Clear(SKColors.Tomato);
        using var imagem = superficie.Snapshot();
        using var dados = imagem.Encode(SKEncodedImageFormat.Jpeg, 85);
        return dados.ToArray();
    }

    private static MultipartFormDataContent Selfie(string campo = "selfie")
    {
        var form = new MultipartFormDataContent();
        var conteudo = new ByteArrayContent(Jpeg());
        conteudo.Headers.ContentType = new MediaTypeHeaderValue("image/jpeg");
        form.Add(conteudo, campo, "selfie.jpg");
        return form;
    }

    private sealed record Cenario(HttpClient Fotografo, EventoResponse Evento, Guid FotoId);

    /// <summary>Evento publicado com uma foto já indexada, como o fotógrafo deixaria.</summary>
    private async Task<Cenario> EventoPublicadoAsync(int diasRetencao = 30, DateOnly? data = null, bool publicar = true)
    {
        var http = api.CreateClient();
        http.Autenticar(await http.CadastrarAsync());
        var criado = await http.PostAsJsonAsync("/api/eventos",
            new EventoRequest("Triatlo", data ?? new DateOnly(2026, 12, 5), 9m, DiasRetencao: diasRetencao), Cliente.Json);
        var evento = await criado.LerAsync<EventoResponse>();

        var form = new MultipartFormDataContent();
        var conteudo = new ByteArrayContent(Jpeg());
        conteudo.Headers.ContentType = new MediaTypeHeaderValue("image/jpeg");
        form.Add(conteudo, "arquivos", "linha-de-chegada.jpg");
        var envio = await (await http.PostAsync($"/api/eventos/{evento.Id}/fotos", form)).LerAsync<EnvioResponse>();
        var fotoId = envio.Aceitas.Single().Id;
        await AguardarIndexadaAsync(http, evento.Id, fotoId);

        if (publicar)
            (await http.PostAsync($"/api/eventos/{evento.Id}/publicar", null)).EnsureSuccessStatusCode();
        return new Cenario(http, evento, fotoId);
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

    private static async Task<string> ConsentirAsync(HttpClient anonimo, string codigo)
    {
        var resposta = await anonimo.PostAsync($"/api/publico/eventos/{codigo}/consentimentos", null);
        Assert.Equal(HttpStatusCode.Created, resposta.StatusCode);
        return (await resposta.LerAsync<ConsentimentoResponse>()).Comprovante;
    }

    private static HttpRequestMessage Busca(string codigo, string? comprovante)
    {
        var pedido = new HttpRequestMessage(HttpMethod.Post, $"/api/publico/eventos/{codigo}/busca") { Content = Selfie() };
        if (comprovante is not null)
            pedido.Headers.Add(Consentimento, comprovante);
        return pedido;
    }

    [Fact]
    public async Task Fluxo_do_convidado_consente_busca_e_recebe_so_versoes_com_marca_dagua()
    {
        var c = await EventoPublicadoAsync();
        api.Ia.Encontradas[c.Evento.Id] = [new FotoEncontrada(c.FotoId, 0.83)];
        var convidado = api.CreateClient();

        var comprovante = await ConsentirAsync(convidado, c.Evento.CodigoAcesso);
        var resposta = await convidado.SendAsync(Busca(c.Evento.CodigoAcesso, comprovante));
        var busca = await resposta.LerAsync<BuscaResponse>();

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        Assert.Equal("no-store", resposta.Headers.CacheControl?.ToString());
        var foto = Assert.Single(busca.Fotos);
        Assert.Equal(c.FotoId, foto.Id);
        Assert.Contains("miniaturas", foto.UrlMiniatura);
        Assert.Contains("marca-dagua", foto.UrlVisualizacao);
        Assert.DoesNotContain("originais", foto.UrlMiniatura + foto.UrlVisualizacao);
        Assert.Single(api.Ia.Buscas, b => b.Evento == c.Evento.Id);
    }

    [Fact]
    public async Task Consentimento_fica_registrado_com_termo_finalidade_e_so_o_hash_do_segredo()
    {
        var c = await EventoPublicadoAsync();

        var resposta = await api.CreateClient().PostAsync($"/api/publico/eventos/{c.Evento.CodigoAcesso.ToLowerInvariant()}/consentimentos", null);
        var corpo = await resposta.LerAsync<ConsentimentoResponse>();

        using var escopo = api.Services.CreateScope();
        var banco = escopo.ServiceProvider.GetRequiredService<AppDbContext>();
        var id = Guid.ParseExact(corpo.Comprovante.Split('.')[0], "N");
        var gravado = await banco.Set<ConsentimentoLGPD>().AsNoTracking().SingleAsync(x => x.Id == id);
        Assert.Equal(TermoDePrivacidade.VersaoAtual, gravado.VersaoTermo);
        Assert.Equal(TermoDePrivacidade.Finalidade, gravado.Finalidade);
        Assert.Equal(c.Evento.Id, gravado.EventoId);
        Assert.DoesNotContain(corpo.Comprovante.Split('.')[1], gravado.SegredoHash);
        Assert.True(await banco.Set<RegistroDeAuditoria>().AnyAsync(r => r.ConsentimentoId == id && r.Tipo == TipoDeAuditoria.ConsentimentoRegistrado));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("lixo")]
    [InlineData("00000000000000000000000000000000.AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA")]
    public async Task Sem_consentimento_valido_nao_busca_e_a_ia_nunca_e_chamada(string? comprovante)
    {
        var c = await EventoPublicadoAsync();
        var antes = api.Ia.Buscas.Count(b => b.Evento == c.Evento.Id);

        var resposta = await api.CreateClient().SendAsync(Busca(c.Evento.CodigoAcesso, comprovante));

        Assert.Equal(HttpStatusCode.Forbidden, resposta.StatusCode);
        Assert.Equal(antes, api.Ia.Buscas.Count(b => b.Evento == c.Evento.Id));
    }

    [Fact]
    public async Task Consentimento_de_um_evento_nao_serve_para_buscar_em_outro()
    {
        var a = await EventoPublicadoAsync();
        var b = await EventoPublicadoAsync();
        api.Ia.Encontradas[b.Evento.Id] = [new FotoEncontrada(b.FotoId, 0.9)];
        var convidado = api.CreateClient();
        var comprovanteDeA = await ConsentirAsync(convidado, a.Evento.CodigoAcesso);

        var resposta = await convidado.SendAsync(Busca(b.Evento.CodigoAcesso, comprovanteDeA));

        Assert.Equal(HttpStatusCode.Forbidden, resposta.StatusCode);
        Assert.DoesNotContain(api.Ia.Buscas, x => x.Evento == b.Evento.Id);
    }

    [Fact]
    public async Task Foto_de_outro_evento_devolvida_pela_ia_nao_chega_ao_convidado()
    {
        var a = await EventoPublicadoAsync();
        var b = await EventoPublicadoAsync();
        // uma IA com defeito misturou eventos: a API tem de barrar mesmo assim
        api.Ia.Encontradas[a.Evento.Id] = [new FotoEncontrada(b.FotoId, 0.99), new FotoEncontrada(a.FotoId, 0.7)];
        var convidado = api.CreateClient();
        var comprovante = await ConsentirAsync(convidado, a.Evento.CodigoAcesso);

        var busca = await (await convidado.SendAsync(Busca(a.Evento.CodigoAcesso, comprovante))).LerAsync<BuscaResponse>();

        Assert.Equal(a.FotoId, Assert.Single(busca.Fotos).Id);
    }

    [Fact]
    public async Task Pagina_do_convidado_recebe_o_evento_e_o_termo_e_o_preco_sem_dados_do_fotografo()
    {
        var cenario = await EventoPublicadoAsync(diasRetencao: 30);

        var resposta = await api.CreateClient().GetAsync($"/api/publico/eventos/{cenario.Evento.CodigoAcesso}");

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        var corpo = await resposta.LerAsync<EventoPublicoResponse>();
        Assert.Equal("Triatlo", corpo.Nome);
        Assert.Equal(new DateOnly(2026, 12, 5).AddDays(30), corpo.ExcluirRostosEm);
        Assert.Equal(TermoDePrivacidade.VersaoAtual, corpo.VersaoTermo);
        var texto = await resposta.Content.ReadAsStringAsync();
        Assert.Equal(9m, corpo.PrecoPorFoto);
        Assert.DoesNotContain(cenario.Evento.Id.ToString(), texto);
    }

    [Fact]
    public async Task Rascunho_codigo_inexistente_e_evento_encerrado_respondem_404_iguais()
    {
        var rascunho = await EventoPublicadoAsync(publicar: false);
        var encerrado = await EventoPublicadoAsync();
        (await encerrado.Fotografo.PostAsync($"/api/eventos/{encerrado.Evento.Id}/encerrar", null)).EnsureSuccessStatusCode();
        var convidado = api.CreateClient();

        var respostas = new[]
        {
            await convidado.PostAsync($"/api/publico/eventos/{rascunho.Evento.CodigoAcesso}/consentimentos", null),
            await convidado.PostAsync("/api/publico/eventos/ZZZZZZZZ/consentimentos", null),
            await convidado.PostAsync($"/api/publico/eventos/{encerrado.Evento.CodigoAcesso}/consentimentos", null),
            await convidado.SendAsync(Busca("ZZZZZZZZ", null)),
            await convidado.GetAsync($"/api/publico/eventos/{rascunho.Evento.CodigoAcesso}"),
            await convidado.GetAsync($"/api/publico/eventos/{encerrado.Evento.CodigoAcesso}"),
            await convidado.GetAsync("/api/publico/eventos/ZZZZZZZZ"),
        };

        Assert.All(respostas, r => Assert.Equal(HttpStatusCode.NotFound, r.StatusCode));
        // o traceId muda a cada resposta; o que não pode mudar é a mensagem
        var titulos = await Task.WhenAll(respostas.Select(async r => (await r.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>()).GetProperty("title").GetString()));
        Assert.Single(titulos.Distinct());
    }

    [Fact]
    public async Task Revogar_bloqueia_a_busca_e_pode_ser_repetido()
    {
        var c = await EventoPublicadoAsync();
        var convidado = api.CreateClient();
        var comprovante = await ConsentirAsync(convidado, c.Evento.CodigoAcesso);
        Assert.Equal(HttpStatusCode.OK, (await convidado.SendAsync(Busca(c.Evento.CodigoAcesso, comprovante))).StatusCode);

        HttpRequestMessage Revogar() { var r = new HttpRequestMessage(HttpMethod.Delete, "/api/publico/consentimentos"); r.Headers.Add(Consentimento, comprovante); return r; }
        var primeira = await convidado.SendAsync(Revogar());
        var segunda = await convidado.SendAsync(Revogar());
        var depois = await convidado.SendAsync(Busca(c.Evento.CodigoAcesso, comprovante));

        Assert.Equal(HttpStatusCode.NoContent, primeira.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, segunda.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, depois.StatusCode);
        using var escopo = api.Services.CreateScope();
        var banco = escopo.ServiceProvider.GetRequiredService<AppDbContext>();
        var id = Guid.ParseExact(comprovante.Split('.')[0], "N");
        Assert.Equal(1, await banco.Set<RegistroDeAuditoria>().CountAsync(r => r.ConsentimentoId == id && r.Tipo == TipoDeAuditoria.ConsentimentoRevogado));
    }

    [Fact]
    public async Task Revogar_sem_comprovante_ou_com_segredo_errado_e_negado()
    {
        var c = await EventoPublicadoAsync();
        var convidado = api.CreateClient();
        var comprovante = await ConsentirAsync(convidado, c.Evento.CodigoAcesso);
        var errado = comprovante.Split('.')[0] + ".AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA";

        var semCabecalho = await convidado.DeleteAsync("/api/publico/consentimentos");
        var pedidoErrado = new HttpRequestMessage(HttpMethod.Delete, "/api/publico/consentimentos");
        pedidoErrado.Headers.Add(Consentimento, errado);

        Assert.Equal(HttpStatusCode.Forbidden, semCabecalho.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await convidado.SendAsync(pedidoErrado)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await convidado.SendAsync(Busca(c.Evento.CodigoAcesso, comprovante))).StatusCode);
    }

    [Fact]
    public async Task Pedido_de_exclusao_apaga_os_rostos_do_titular_revoga_e_audita()
    {
        var c = await EventoPublicadoAsync();
        api.Ia.RostosDoTitular = 2;
        var convidado = api.CreateClient();
        var comprovante = await ConsentirAsync(convidado, c.Evento.CodigoAcesso);
        var pedido = new HttpRequestMessage(HttpMethod.Post, $"/api/publico/eventos/{c.Evento.CodigoAcesso}/exclusao") { Content = Selfie() };
        pedido.Headers.Add(Consentimento, comprovante);

        var resposta = await convidado.SendAsync(pedido);

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        Assert.Equal(2, (await resposta.LerAsync<ExclusaoDoTitularResponse>()).RostosRemovidos);
        Assert.Contains(api.Ia.ExclusoesDoTitular, x => x.Evento == c.Evento.Id);
        Assert.Equal(HttpStatusCode.Forbidden, (await convidado.SendAsync(Busca(c.Evento.CodigoAcesso, comprovante))).StatusCode);
        using var escopo = api.Services.CreateScope();
        var banco = escopo.ServiceProvider.GetRequiredService<AppDbContext>();
        var registro = await banco.Set<RegistroDeAuditoria>().SingleAsync(r => r.EventoId == c.Evento.Id && r.Tipo == TipoDeAuditoria.ExclusaoPedidaPeloTitular);
        Assert.Equal(2, registro.Quantidade);
    }

    [Fact]
    public async Task Pedido_de_exclusao_sem_consentimento_nao_apaga_nada()
    {
        var c = await EventoPublicadoAsync();
        var pedido = new HttpRequestMessage(HttpMethod.Post, $"/api/publico/eventos/{c.Evento.CodigoAcesso}/exclusao") { Content = Selfie() };

        var resposta = await api.CreateClient().SendAsync(pedido);

        Assert.Equal(HttpStatusCode.Forbidden, resposta.StatusCode);
        Assert.DoesNotContain(api.Ia.ExclusoesDoTitular, x => x.Evento == c.Evento.Id);
    }

    [Fact]
    public async Task Selfie_ruim_volta_422_com_a_mensagem_e_ia_fora_do_ar_volta_503()
    {
        var c = await EventoPublicadoAsync();
        var convidado = api.CreateClient();
        var comprovante = await ConsentirAsync(convidado, c.Evento.CodigoAcesso);

        api.Ia.FalhasNaSelfie[c.Evento.Id] = new RegraDeNegocioException("Não encontramos um rosto na selfie.");
        var ruim = await convidado.SendAsync(Busca(c.Evento.CodigoAcesso, comprovante));
        api.Ia.FalhasNaSelfie[c.Evento.Id] = new FalhaTemporariaException("fora do ar");
        var fora = await convidado.SendAsync(Busca(c.Evento.CodigoAcesso, comprovante));

        Assert.Equal(HttpStatusCode.UnprocessableEntity, ruim.StatusCode);
        Assert.Contains("Não encontramos um rosto", await ruim.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.ServiceUnavailable, fora.StatusCode);
        Assert.DoesNotContain("fora do ar", await fora.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Pedido_sem_a_selfie_e_recusado()
    {
        var c = await EventoPublicadoAsync();
        var convidado = api.CreateClient();
        var comprovante = await ConsentirAsync(convidado, c.Evento.CodigoAcesso);
        var pedido = new HttpRequestMessage(HttpMethod.Post, $"/api/publico/eventos/{c.Evento.CodigoAcesso}/busca") { Content = Selfie("outro-campo") };
        pedido.Headers.Add(Consentimento, comprovante);

        var resposta = await convidado.SendAsync(pedido);

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
    }

    [Fact]
    public async Task Ao_fim_da_retencao_os_rostos_somem_a_busca_fecha_e_a_prova_fica()
    {
        // evento de 2026-01-01 com 1 dia de retenção: a biometria venceu em 2026-01-02
        var c = await EventoPublicadoAsync(diasRetencao: 1, data: new DateOnly(2026, 1, 1));
        api.Ia.DefinirRostosDoEvento(c.Evento.Id, 5);
        var convidado = api.CreateClient();
        var comprovante = await ConsentirAsync(convidado, c.Evento.CodigoAcesso);

        using (var escopo = api.Services.CreateScope())
            await escopo.ServiceProvider.GetRequiredService<RetencaoDeBiometriaService>().ExecutarAsync(CancellationToken.None);

        Assert.True(api.Ia.EventoApagado(c.Evento.Id));
        Assert.Equal(HttpStatusCode.NotFound, (await convidado.SendAsync(Busca(c.Evento.CodigoAcesso, comprovante))).StatusCode);
        using var verificacao = api.Services.CreateScope();
        var banco = verificacao.ServiceProvider.GetRequiredService<AppDbContext>();
        var registro = await banco.Set<RegistroDeAuditoria>().SingleAsync(r => r.EventoId == c.Evento.Id && r.Tipo == TipoDeAuditoria.BiometriaDoEventoExcluida);
        Assert.Equal(5, registro.Quantidade);
        // o fotógrafo não consegue mais subir fotos num evento sem biometria
        var form = new MultipartFormDataContent { { new ByteArrayContent(Jpeg()), "arquivos", "x.jpg" } };
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await c.Fotografo.PostAsync($"/api/eventos/{c.Evento.Id}/fotos", form)).StatusCode);
    }

    [Fact]
    public async Task Evento_dentro_do_prazo_de_retencao_nao_e_tocado()
    {
        var c = await EventoPublicadoAsync(diasRetencao: 180, data: DateOnly.FromDateTime(DateTime.UtcNow));

        using (var escopo = api.Services.CreateScope())
            await escopo.ServiceProvider.GetRequiredService<RetencaoDeBiometriaService>().ExecutarAsync(CancellationToken.None);

        Assert.False(api.Ia.EventoApagado(c.Evento.Id));
    }

    [Fact]
    public async Task Respostas_trazem_os_cabecalhos_de_seguranca()
    {
        var resposta = await api.CreateClient().GetAsync("/saude/viva");
        var api404 = await api.CreateClient().GetAsync("/api/publico/eventos/ZZZZZZZZ/inexistente");

        foreach (var r in new[] { resposta, api404 })
        {
            Assert.Equal("nosniff", r.Headers.GetValues("X-Content-Type-Options").Single());
            Assert.Equal("DENY", r.Headers.GetValues("X-Frame-Options").Single());
            Assert.Equal("no-referrer", r.Headers.GetValues("Referrer-Policy").Single());
            Assert.Contains("default-src \'none\'", r.Headers.GetValues("Content-Security-Policy").Single());
            Assert.Contains("camera=()", r.Headers.GetValues("Permissions-Policy").Single());
        }
    }

    [Fact]
    public async Task Rotas_da_api_nao_sao_guardadas_em_cache()
    {
        var http = api.CreateClient();
        var sessao = await http.CadastrarAsync();
        http.Autenticar(sessao);

        var resposta = await http.GetAsync("/api/auth/eu");

        Assert.Equal("no-store", resposta.Headers.CacheControl?.ToString());
    }

    [Fact]
    public async Task Busca_publica_passa_do_limite_e_volta_429_com_retry_after()
    {
        using var limitada = api.WithWebHostBuilder(b => b.UseSetting("Limites:PublicoPorMinuto", "3"));
        var http = limitada.CreateClient();

        var codigos = new List<HttpStatusCode>();
        for (var i = 0; i < 5; i++)
            codigos.Add((await http.PostAsync("/api/publico/eventos/ZZZZZZZZ/consentimentos", null)).StatusCode);
        var estourada = await http.PostAsync("/api/publico/eventos/ZZZZZZZZ/consentimentos", null);

        Assert.Equal([HttpStatusCode.NotFound, HttpStatusCode.NotFound, HttpStatusCode.NotFound, HttpStatusCode.TooManyRequests, HttpStatusCode.TooManyRequests], codigos);
        Assert.True(estourada.Headers.RetryAfter?.Delta > TimeSpan.Zero);
        Assert.Contains("Muitas requisições", await estourada.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Login_tem_limite_proprio_e_saude_nunca_e_limitada()
    {
        using var limitada = api.WithWebHostBuilder(b =>
        {
            b.UseSetting("Limites:AutenticacaoPorMinuto", "2");
            b.UseSetting("Limites:GlobalPorMinuto", "5");
        });
        var http = limitada.CreateClient();

        var logins = new List<HttpStatusCode>();
        for (var i = 0; i < 3; i++)
            logins.Add((await http.PostAsJsonAsync("/api/auth/login", new { email = "ninguem@exemplo.test", senha = "senha-errada-123" })).StatusCode);
        for (var i = 0; i < 20; i++)
            Assert.Equal(HttpStatusCode.OK, (await http.GetAsync("/saude/viva")).StatusCode);

        Assert.Equal(HttpStatusCode.TooManyRequests, logins[2]);
        Assert.NotEqual(HttpStatusCode.TooManyRequests, logins[0]);
    }

    [Fact]
    public async Task Cors_so_libera_a_origem_da_lista()
    {
        using var comCors = api.WithWebHostBuilder(b => b.UseSetting("Cors:Origens:0", "https://app.exemplo.test"));
        var http = comCors.CreateClient();

        HttpRequestMessage Preflight(string origem)
        {
            var r = new HttpRequestMessage(HttpMethod.Options, "/api/publico/eventos/ZZZZZZZZ/busca");
            r.Headers.Add("Origin", origem);
            r.Headers.Add("Access-Control-Request-Method", "POST");
            r.Headers.Add("Access-Control-Request-Headers", "x-consentimento");
            return r;
        }

        var permitida = await http.SendAsync(Preflight("https://app.exemplo.test"));
        var negada = await http.SendAsync(Preflight("https://sitio-malicioso.test"));

        Assert.Equal("https://app.exemplo.test", permitida.Headers.GetValues("Access-Control-Allow-Origin").Single());
        Assert.Contains("x-consentimento", permitida.Headers.GetValues("Access-Control-Allow-Headers").Single(), StringComparison.OrdinalIgnoreCase);
        Assert.False(negada.Headers.Contains("Access-Control-Allow-Origin"));
    }

    [Fact]
    public async Task Sem_cors_configurado_nenhuma_origem_externa_e_liberada()
    {
        var pedido = new HttpRequestMessage(HttpMethod.Get, "/saude/viva");
        pedido.Headers.Add("Origin", "https://qualquer.test");

        var resposta = await api.CreateClient().SendAsync(pedido);

        Assert.False(resposta.Headers.Contains("Access-Control-Allow-Origin"));
    }

    [Fact]
    public void Fora_do_desenvolvimento_a_api_recusa_subir_com_segredo_de_exemplo()
    {
        using var producao = api.WithWebHostBuilder(b =>
        {
            b.UseEnvironment("Production");
            b.UseSetting("Jwt:Chave", "troque-por-um-segredo-aleatorio-com-32-ou-mais-caracteres");
        });

        var erro = Assert.Throws<InvalidOperationException>(() => producao.CreateClient());

        Assert.Contains("Jwt:Chave", erro.Message);
        Assert.DoesNotContain("troque-por-um-segredo", erro.Message);
    }

    [Fact]
    public void Em_producao_com_segredos_de_verdade_a_api_sobe()
    {
        using var producao = api.WithWebHostBuilder(b =>
        {
            b.UseEnvironment("Production");
            b.UseSetting("Pagamento:PermitirSimuladoEmProducao", "true");
        });

        using var http = producao.CreateClient();

        Assert.NotNull(http);
    }

    [Fact]
    public void Em_producao_a_api_recusa_o_provedor_de_pagamento_simulado_sem_permissao_explicita()
    {
        using var producao = api.WithWebHostBuilder(b => b.UseEnvironment("Production"));

        var erro = Assert.Throws<InvalidOperationException>(() => producao.CreateClient());

        Assert.Contains("simulado", erro.Message, StringComparison.OrdinalIgnoreCase);
    }
}
