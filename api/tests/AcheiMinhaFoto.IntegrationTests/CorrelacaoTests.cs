using System.Net.Http.Headers;
using System.Net.Http.Json;
using AcheiMinhaFoto.Application.Eventos;
using AcheiMinhaFoto.Application.Fotos;
using SkiaSharp;

namespace AcheiMinhaFoto.IntegrationTests;

[Collection(ApiCollection.Nome)]
public class CorrelacaoTests(ApiFactory api)
{
    private const string Cabecalho = "X-Correlation-Id";

    [Fact]
    public async Task Devolve_o_identificador_recebido_e_cria_um_quando_nao_vem_ou_nao_serve()
    {
        var http = api.CreateClient();

        async Task<string> PedirAsync(string? enviado)
        {
            var pedido = new HttpRequestMessage(HttpMethod.Get, "/saude/viva");
            if (enviado is not null)
                pedido.Headers.TryAddWithoutValidation(Cabecalho, enviado);
            return (await http.SendAsync(pedido)).Headers.GetValues(Cabecalho).Single();
        }

        Assert.Equal("pedido-de-teste-1", await PedirAsync("pedido-de-teste-1"));
        Assert.Matches("^[0-9a-f]{32}$", await PedirAsync(null));
        Assert.Matches("^[0-9a-f]{32}$", await PedirAsync("tem espaco e {chaves}"));
    }

    [Fact]
    public async Task O_identificador_do_envio_chega_ate_a_indexacao_passando_pela_fila_e_pelas_retentativas()
    {
        var http = api.CreateClient();
        http.Autenticar(await http.CadastrarAsync());
        var criado = await http.PostAsJsonAsync("/api/eventos", new EventoRequest("Rastreio", new DateOnly(2026, 12, 5), 9m), Cliente.Json);
        var evento = await criado.LerAsync<EventoResponse>();
        api.Ia.FalharTemporariamente(evento.Id, 1);

        using var superficie = SKSurface.Create(new SKImageInfo(300, 200));
        using var imagem = superficie.Snapshot();
        using var dados = imagem.Encode(SKEncodedImageFormat.Jpeg, 80);
        var arquivo = new ByteArrayContent(dados.ToArray());
        arquivo.Headers.ContentType = new MediaTypeHeaderValue("image/jpeg");
        var form = new MultipartFormDataContent { { arquivo, "arquivos", "largada.jpg" } };
        var envio = new HttpRequestMessage(HttpMethod.Post, $"/api/eventos/{evento.Id}/fotos") { Content = form };
        envio.Headers.Add(Cabecalho, "envio-rastreado-42");

        var fotoId = (await (await http.SendAsync(envio)).LerAsync<EnvioResponse>()).Aceitas.Single().Id;

        using var prazo = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        while (api.Ia.Correlacoes(fotoId).Count < 2)
            await Task.Delay(100, prazo.Token);
        Assert.All(api.Ia.Correlacoes(fotoId), id => Assert.Equal("envio-rastreado-42", id));
    }
}
