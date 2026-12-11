using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json.Serialization;
using System.Threading.Channels;
using AcheiMinhaFoto.Application.Autenticacao;
using AcheiMinhaFoto.Application.Eventos;
using AcheiMinhaFoto.Application.Indexacao;
using AcheiMinhaFoto.Domain.Fotos;
using AcheiMinhaFoto.Domain.Usuarios;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.SignalR;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Extensions.DependencyInjection;
using SkiaSharp;

namespace AcheiMinhaFoto.IntegrationTests;

[Collection(ApiCollection.Nome)]
public class ProgressoHubTests(ApiFactory api)
{
    private static readonly TimeSpan Limite = TimeSpan.FromSeconds(20);

    private static byte[] Jpeg()
    {
        using var superficie = SKSurface.Create(new SKImageInfo(400, 300));
        superficie.Canvas.Clear(SKColors.Orange);
        using var imagem = superficie.Snapshot();
        using var dados = imagem.Encode(SKEncodedImageFormat.Jpeg, 85);
        return dados.ToArray();
    }

    private HubConnection Conectar(string? token)
    {
        _ = api.CreateClient(); // garante que o servidor de teste existe
        return new HubConnectionBuilder()
            .WithUrl(new Uri(api.Server.BaseAddress, "/hubs/progresso"), opcoes =>
            {
                opcoes.HttpMessageHandlerFactory = _ => api.Server.CreateHandler();
                // o servidor de teste fala long polling sem precisar de um socket de verdade
                opcoes.Transports = HttpTransportType.LongPolling;
                opcoes.AccessTokenProvider = () => Task.FromResult(token);
            })
            .AddJsonProtocol(o => o.PayloadSerializerOptions.Converters.Add(new JsonStringEnumConverter()))
            .Build();
    }

    private async Task<(HttpClient Http, TokensResponse Sessao, Guid EventoId)> EventoAsync()
    {
        var http = api.CreateClient();
        var sessao = await http.CadastrarAsync();
        http.Autenticar(sessao);
        var criado = await http.PostAsJsonAsync("/api/eventos", new EventoRequest("Festival", new DateOnly(2026, 12, 6), 12m), Cliente.Json);
        return (http, sessao, (await criado.LerAsync<EventoResponse>()).Id);
    }

    [Fact]
    public async Task Recebe_o_progresso_da_foto_em_tempo_real_e_o_resumo_do_evento()
    {
        var (http, sessao, eventoId) = await EventoAsync();
        var recebidos = Channel.CreateUnbounded<ProgressoDoEvento>();
        await using var hub = Conectar(sessao.AccessToken);
        hub.On<ProgressoDoEvento>("ProgressoAtualizado", p => recebidos.Writer.TryWrite(p));
        await hub.StartAsync();
        await hub.InvokeAsync("EntrarNoEvento", eventoId);

        var form = new MultipartFormDataContent();
        var conteudo = new ByteArrayContent(Jpeg());
        conteudo.Headers.ContentType = new MediaTypeHeaderValue("image/jpeg");
        form.Add(conteudo, "arquivos", "palco.jpg");
        await http.PostAsync($"/api/eventos/{eventoId}/fotos", form);

        using var prazo = new CancellationTokenSource(Limite);
        var vistos = new List<ProgressoDoEvento>();
        while (vistos.LastOrDefault()?.Foto.Status != StatusFoto.Indexada)
            vistos.Add(await recebidos.Reader.ReadAsync(prazo.Token));

        Assert.Equal([StatusFoto.Processando, StatusFoto.Indexada], vistos.Select(p => p.Foto.Status));
        Assert.All(vistos, p => Assert.Equal(eventoId, p.Foto.EventoId));
        Assert.Equal(new ResumoDoEvento(eventoId, 1, 0, 1, 0, 0), vistos[0].Resumo);
        Assert.Equal(new ResumoDoEvento(eventoId, 1, 0, 0, 1, 0), vistos[1].Resumo);
        Assert.Equal(api.Ia.RostosPorFoto, vistos[1].Foto.QuantidadeRostos);
    }

    [Fact]
    public async Task Quem_nao_entrou_no_grupo_do_evento_nao_recebe_nada()
    {
        var (http, _, eventoId) = await EventoAsync();
        var (_, outraSessao, _) = await EventoAsync();
        var recebidos = Channel.CreateUnbounded<ProgressoDoEvento>();
        await using var hub = Conectar(outraSessao.AccessToken);
        hub.On<ProgressoDoEvento>("ProgressoAtualizado", p => recebidos.Writer.TryWrite(p));
        await hub.StartAsync();

        var form = new MultipartFormDataContent();
        var conteudo = new ByteArrayContent(Jpeg());
        conteudo.Headers.ContentType = new MediaTypeHeaderValue("image/jpeg");
        form.Add(conteudo, "arquivos", "palco.jpg");
        await http.PostAsync($"/api/eventos/{eventoId}/fotos", form);
        await Task.Delay(TimeSpan.FromSeconds(2));

        Assert.False(recebidos.Reader.TryRead(out _));
    }

    [Fact]
    public async Task Fotografo_nao_entra_no_grupo_de_evento_alheio()
    {
        var (_, _, eventoAlheio) = await EventoAsync();
        var (_, minhaSessao, _) = await EventoAsync();
        await using var hub = Conectar(minhaSessao.AccessToken);
        await hub.StartAsync();

        var erro = await Assert.ThrowsAsync<HubException>(() => hub.InvokeAsync("EntrarNoEvento", eventoAlheio));

        Assert.Contains("Evento não encontrado", erro.Message);
    }

    [Fact]
    public async Task Admin_entra_no_grupo_de_qualquer_evento()
    {
        var (_, _, eventoAlheio) = await EventoAsync();
        var http = api.CreateClient();
        var login = await http.PostAsJsonAsync("/api/auth/login", new LoginRequest(ApiFactory.AdminEmail, ApiFactory.AdminSenha), Cliente.Json);
        var admin = await login.LerAsync<TokensResponse>();
        await using var hub = Conectar(admin.AccessToken);
        await hub.StartAsync();

        await hub.InvokeAsync("EntrarNoEvento", eventoAlheio);
    }

    [Fact]
    public async Task Convidado_nao_usa_o_hub_dos_fotografos()
    {
        var http = api.CreateClient();
        var convidado = await http.CadastrarAsync(Perfil.Convidado);
        await using var hub = Conectar(convidado.AccessToken);

        await Assert.ThrowsAnyAsync<Exception>(() => hub.StartAsync());
    }

    [Fact]
    public async Task Sem_token_nao_conecta()
    {
        await using var hub = Conectar(token: null);

        await Assert.ThrowsAnyAsync<Exception>(() => hub.StartAsync());
    }

    [Fact]
    public async Task Token_na_query_vale_so_no_hub()
    {
        var http = api.CreateClient();
        var sessao = await http.CadastrarAsync();

        var negociar = await http.PostAsync($"/hubs/progresso/negotiate?negotiateVersion=1&access_token={sessao.AccessToken}", null);
        var semToken = await http.PostAsync("/hubs/progresso/negotiate?negotiateVersion=1", null);
        var foraDoHub = await http.GetAsync($"/api/eventos?access_token={sessao.AccessToken}");

        Assert.Equal(HttpStatusCode.OK, negociar.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, semToken.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, foraDoHub.StatusCode);
    }
}
