using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using AcheiMinhaFoto.Application.Abstracoes;
using AcheiMinhaFoto.Application.Eventos;
using AcheiMinhaFoto.Application.Fotos;
using AcheiMinhaFoto.Application.Indexacao;
using AcheiMinhaFoto.Domain.Fotos;
using AcheiMinhaFoto.Infrastructure.Mensageria;
using Microsoft.Extensions.DependencyInjection;
using RabbitMQ.Client;
using SkiaSharp;

namespace AcheiMinhaFoto.IntegrationTests;

[Collection(ApiCollection.Nome)]
public class ProcessamentoTests(ApiFactory api)
{
    private static readonly TimeSpan Limite = TimeSpan.FromSeconds(30);

    private static byte[] Jpeg()
    {
        using var superficie = SKSurface.Create(new SKImageInfo(600, 400));
        superficie.Canvas.Clear(SKColors.SteelBlue);
        using var imagem = superficie.Snapshot();
        using var dados = imagem.Encode(SKEncodedImageFormat.Jpeg, 85);
        return dados.ToArray();
    }

    private sealed record Cenario(HttpClient Http, Guid EventoId, string Rota);

    private async Task<Cenario> NovoEventoAsync()
    {
        var http = api.CreateClient();
        http.Autenticar(await http.CadastrarAsync());
        var criado = await http.PostAsJsonAsync("/api/eventos", new EventoRequest("Maratona", new DateOnly(2026, 12, 5), 9m), Cliente.Json);
        var evento = await criado.LerAsync<EventoResponse>();
        return new Cenario(http, evento.Id, $"/api/eventos/{evento.Id}");
    }

    private static async Task<Guid> EnviarFotoAsync(Cenario c)
    {
        var form = new MultipartFormDataContent();
        var conteudo = new ByteArrayContent(Jpeg());
        conteudo.Headers.ContentType = new MediaTypeHeaderValue("image/jpeg");
        form.Add(conteudo, "arquivos", "corrida.jpg");
        var resposta = await c.Http.PostAsync($"{c.Rota}/fotos", form);
        resposta.EnsureSuccessStatusCode();
        return (await resposta.LerAsync<EnvioResponse>()).Aceitas.Single().Id;
    }

    private static async Task<FotoResponse> AguardarAsync(Cenario c, Guid fotoId, Func<FotoResponse, bool> pronto)
    {
        using var prazo = new CancellationTokenSource(Limite);
        FotoResponse? ultima = null;
        while (!prazo.IsCancellationRequested)
        {
            var lista = await (await c.Http.GetAsync($"{c.Rota}/fotos?tamanho=100")).LerAsync<Pagina<FotoResponse>>();
            ultima = lista.Itens.Single(f => f.Id == fotoId);
            if (pronto(ultima))
                return ultima;
            await Task.Delay(150);
        }

        throw new TimeoutException($"A foto ficou em {ultima?.Status} ({ultima?.MotivoDaFalha}).");
    }

    private async Task<uint> MensagensMortasAsync()
    {
        var conexao = await api.Services.GetRequiredService<ConexaoRabbitMq>().ObterAsync(CancellationToken.None);
        await using var canal = await conexao.CreateChannelAsync();
        return (await canal.QueueDeclarePassiveAsync(TopologiaDeIndexacao.FilaDeMortas)).MessageCount;
    }

    [Fact]
    public async Task Foto_enviada_e_indexada_em_segundo_plano()
    {
        var c = await NovoEventoAsync();

        var fotoId = await EnviarFotoAsync(c);
        var foto = await AguardarAsync(c, fotoId, f => f.Status == StatusFoto.Indexada);

        Assert.Equal(api.Ia.RostosPorFoto, foto.QuantidadeRostos);
        Assert.Null(foto.MotivoDaFalha);
        Assert.Equal(1, api.Ia.Chamadas(fotoId));
    }

    [Fact]
    public async Task Ia_instavel_nao_perde_a_foto_porque_a_fila_tenta_de_novo()
    {
        var c = await NovoEventoAsync();
        api.Ia.FalharTemporariamente(c.EventoId, vezes: 2);

        var fotoId = await EnviarFotoAsync(c);
        await AguardarAsync(c, fotoId, f => f.Status == StatusFoto.Indexada);

        Assert.Equal(3, api.Ia.Chamadas(fotoId));
    }

    [Fact]
    public async Task Ia_fora_do_ar_esgota_as_tentativas_vai_para_a_fila_de_mortas_e_pode_ser_reprocessada()
    {
        var c = await NovoEventoAsync();
        api.Ia.ForaDoAr(c.EventoId, true);
        var mortasAntes = await MensagensMortasAsync();

        var fotoId = await EnviarFotoAsync(c);
        var falhou = await AguardarAsync(c, fotoId, f => f.Status == StatusFoto.Falhou);

        Assert.Equal(4, api.Ia.Chamadas(fotoId));
        Assert.Contains("4 tentativas", falhou.MotivoDaFalha);
        Assert.Equal(mortasAntes + 1, await MensagensMortasAsync());

        // a IA volta: o fotógrafo reprocessa e a foto entra normalmente
        api.Ia.ForaDoAr(c.EventoId, false);
        var resposta = await c.Http.PostAsync($"{c.Rota}/fotos/{fotoId}/reprocessar", content: null);
        Assert.Equal(1, (await resposta.LerAsync<ReprocessamentoResponse>()).Reenfileiradas);
        await AguardarAsync(c, fotoId, f => f.Status == StatusFoto.Indexada);
    }

    [Fact]
    public async Task Imagem_recusada_pela_ia_falha_na_primeira_tentativa_sem_repetir()
    {
        var c = await NovoEventoAsync();
        api.Ia.RecusarImagens(c.EventoId, true);

        var fotoId = await EnviarFotoAsync(c);
        var foto = await AguardarAsync(c, fotoId, f => f.Status == StatusFoto.Falhou);

        Assert.Equal(1, api.Ia.Chamadas(fotoId));
        Assert.Equal("O arquivo não é uma imagem válida.", foto.MotivoDaFalha);
    }

    [Fact]
    public async Task Reprocessar_todas_as_que_falharam()
    {
        var c = await NovoEventoAsync();
        api.Ia.RecusarImagens(c.EventoId, true);
        var a = await EnviarFotoAsync(c);
        var b = await EnviarFotoAsync(c);
        await AguardarAsync(c, a, f => f.Status == StatusFoto.Falhou);
        await AguardarAsync(c, b, f => f.Status == StatusFoto.Falhou);

        api.Ia.RecusarImagens(c.EventoId, false);
        var resposta = await c.Http.PostAsync($"{c.Rota}/processamento/reprocessar", content: null);

        Assert.Equal(2, (await resposta.LerAsync<ReprocessamentoResponse>()).Reenfileiradas);
        await AguardarAsync(c, a, f => f.Status == StatusFoto.Indexada);
        await AguardarAsync(c, b, f => f.Status == StatusFoto.Indexada);
        var resumo = await (await c.Http.GetAsync($"{c.Rota}/processamento")).LerAsync<ResumoDoEvento>();
        Assert.Equal(new ResumoDoEvento(c.EventoId, 2, 0, 0, 2, 0), resumo);
    }

    [Fact]
    public async Task So_reprocessa_foto_que_falhou()
    {
        var c = await NovoEventoAsync();
        var fotoId = await EnviarFotoAsync(c);
        await AguardarAsync(c, fotoId, f => f.Status == StatusFoto.Indexada);

        var resposta = await c.Http.PostAsync($"{c.Rota}/fotos/{fotoId}/reprocessar", content: null);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, resposta.StatusCode);
    }

    [Fact]
    public async Task Mensagem_duplicada_nao_indexa_duas_vezes()
    {
        var c = await NovoEventoAsync();
        var fotoId = await EnviarFotoAsync(c);
        await AguardarAsync(c, fotoId, f => f.Status == StatusFoto.Indexada);

        await api.Services.GetRequiredService<IFilaDeIndexacao>().PublicarAsync(new MensagemDeIndexacao(fotoId, c.EventoId), CancellationToken.None);
        await api.Services.GetRequiredService<IFilaDeIndexacao>().PublicarAsync(new MensagemDeIndexacao(fotoId, c.EventoId), CancellationToken.None);
        await Task.Delay(TimeSpan.FromSeconds(2));

        Assert.Equal(1, api.Ia.Chamadas(fotoId));
    }

    [Fact]
    public async Task Mensagem_de_foto_excluida_e_descartada_sem_ir_para_a_fila_de_mortas()
    {
        var mortasAntes = await MensagensMortasAsync();

        await api.Services.GetRequiredService<IFilaDeIndexacao>()
            .PublicarAsync(new MensagemDeIndexacao(Guid.NewGuid(), Guid.NewGuid()), CancellationToken.None);
        await Task.Delay(TimeSpan.FromSeconds(1.5));

        Assert.Equal(mortasAntes, await MensagensMortasAsync());
    }

    [Fact]
    public async Task Mensagem_ilegivel_vai_direto_para_a_fila_de_mortas()
    {
        var mortasAntes = await MensagensMortasAsync();
        var conexao = await api.Services.GetRequiredService<ConexaoRabbitMq>().ObterAsync(CancellationToken.None);
        await using (var canal = await conexao.CreateChannelAsync(new CreateChannelOptions(true, true)))
        {
            await canal.BasicPublishAsync(TopologiaDeIndexacao.Exchange, TopologiaDeIndexacao.ChavePrincipal, mandatory: true,
                new BasicProperties { Persistent = true }, Encoding.UTF8.GetBytes("isto não é json"));
        }

        using var prazo = new CancellationTokenSource(Limite);
        while (await MensagensMortasAsync() == mortasAntes && !prazo.IsCancellationRequested)
            await Task.Delay(150);

        Assert.Equal(mortasAntes + 1, await MensagensMortasAsync());
    }

    [Fact]
    public async Task Resumo_mostra_a_contagem_por_estado()
    {
        var c = await NovoEventoAsync();
        Assert.Equal(new ResumoDoEvento(c.EventoId, 0, 0, 0, 0, 0),
            await (await c.Http.GetAsync($"{c.Rota}/processamento")).LerAsync<ResumoDoEvento>());

        var fotoId = await EnviarFotoAsync(c);
        await AguardarAsync(c, fotoId, f => f.Status == StatusFoto.Indexada);

        Assert.Equal(new ResumoDoEvento(c.EventoId, 1, 0, 0, 1, 0),
            await (await c.Http.GetAsync($"{c.Rota}/processamento")).LerAsync<ResumoDoEvento>());
    }

    [Fact]
    public async Task Outro_fotografo_nao_ve_nem_reprocessa()
    {
        var c = await NovoEventoAsync();
        var fotoId = await EnviarFotoAsync(c);
        var intruso = api.CreateClient();
        intruso.Autenticar(await intruso.CadastrarAsync());

        Assert.Equal(HttpStatusCode.NotFound, (await intruso.GetAsync($"{c.Rota}/processamento")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await intruso.PostAsync($"{c.Rota}/processamento/reprocessar", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await intruso.PostAsync($"{c.Rota}/fotos/{fotoId}/reprocessar", null)).StatusCode);
    }

    [Fact]
    public async Task Sem_login_o_processamento_responde_401()
    {
        var resposta = await api.CreateClient().GetAsync($"/api/eventos/{Guid.NewGuid()}/processamento");

        Assert.Equal(HttpStatusCode.Unauthorized, resposta.StatusCode);
    }

    [Fact]
    public async Task Excluir_foto_e_evento_apaga_os_rostos_na_ia()
    {
        var c = await NovoEventoAsync();
        var fotoId = await EnviarFotoAsync(c);
        await AguardarAsync(c, fotoId, f => f.Status == StatusFoto.Indexada);

        Assert.Equal(HttpStatusCode.NoContent, (await c.Http.DeleteAsync($"{c.Rota}/fotos/{fotoId}")).StatusCode);
        Assert.True(api.Ia.FotoApagada(fotoId));

        Assert.Equal(HttpStatusCode.NoContent, (await c.Http.DeleteAsync(c.Rota)).StatusCode);
        Assert.True(api.Ia.EventoApagado(c.EventoId));
    }

    [Fact]
    public async Task Consumidor_volta_sozinho_depois_que_o_broker_reinicia()
    {
        var c = await NovoEventoAsync();
        var fotoAntes = await EnviarFotoAsync(c);
        await AguardarAsync(c, fotoAntes, f => f.Status == StatusFoto.Indexada);

        await api.ReiniciarFilaAsync();
        // o broker perde a conexão; o consumidor reconecta e a fila volta a ter consumidor
        var fotoDepois = await EnviarComRepeticaoAsync(c);

        await AguardarAsync(c, fotoDepois, f => f.Status == StatusFoto.Indexada);
    }

    /// <summary>Logo depois do reinício o broker ainda pode estar subindo; a foto fica salva de qualquer jeito.</summary>
    private static async Task<Guid> EnviarComRepeticaoAsync(Cenario c)
    {
        using var prazo = new CancellationTokenSource(Limite);
        while (true)
        {
            try
            {
                return await EnviarFotoAsync(c);
            }
            catch (HttpRequestException) when (!prazo.IsCancellationRequested)
            {
                await Task.Delay(500);
            }
        }
    }

    [Fact]
    public async Task Saude_pronta_fica_degradada_sem_a_ia_mas_continua_respondendo_200()
    {
        api.Ia.SaudeForaDoAr = true;
        try
        {
            var resposta = await api.CreateClient().GetAsync("/saude/pronta");

            Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
            Assert.Equal("Degraded", await resposta.Content.ReadAsStringAsync());
        }
        finally
        {
            api.Ia.SaudeForaDoAr = false;
        }
    }

    [Fact]
    public async Task Saude_pronta_informa_o_rabbitmq()
    {
        var resposta = await api.CreateClient().GetAsync("/saude/pronta");

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        Assert.Equal("Healthy", await resposta.Content.ReadAsStringAsync());
    }
}
