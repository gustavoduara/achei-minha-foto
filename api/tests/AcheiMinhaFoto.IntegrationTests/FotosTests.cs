using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using AcheiMinhaFoto.Application.Abstracoes;
using AcheiMinhaFoto.Application.Eventos;
using AcheiMinhaFoto.Application.Fotos;
using SkiaSharp;

namespace AcheiMinhaFoto.IntegrationTests;

[Collection(ApiCollection.Nome)]
public class FotosTests(ApiFactory api)
{
    private static byte[] Jpeg(int largura = 900, int altura = 600)
    {
        using var superficie = SKSurface.Create(new SKImageInfo(largura, altura));
        superficie.Canvas.Clear(SKColors.SeaGreen);
        using var imagem = superficie.Snapshot();
        using var dados = imagem.Encode(SKEncodedImageFormat.Jpeg, 90);
        return dados.ToArray();
    }

    private static MultipartFormDataContent Lote(params (string Nome, byte[] Bytes)[] arquivos)
    {
        var form = new MultipartFormDataContent();
        foreach (var (nome, bytes) in arquivos)
        {
            var conteudo = new ByteArrayContent(bytes);
            // o tipo declarado é propositalmente sempre o mesmo: vale o conteúdo
            conteudo.Headers.ContentType = new MediaTypeHeaderValue("image/jpeg");
            form.Add(conteudo, "arquivos", nome);
        }
        return form;
    }

    private async Task<(HttpClient Http, string Rota, Guid EventoId)> EventoAsync()
    {
        var http = api.CreateClient();
        http.Autenticar(await http.CadastrarAsync());
        var criado = await http.PostAsJsonAsync("/api/eventos",
            new EventoRequest("Corrida", new DateOnly(2026, 12, 1), 8m), Cliente.Json);
        var evento = await criado.LerAsync<EventoResponse>();
        return (http, $"/api/eventos/{evento.Id}/fotos", evento.Id);
    }

    [Fact]
    public async Task Envia_um_lote_e_entrega_as_versoes_por_url_temporaria()
    {
        var (http, rota, _) = await EventoAsync();
        var original = Jpeg();

        var resposta = await http.PostAsync(rota, Lote(("boa.jpg", original), ("falsa.jpg", "não é imagem"u8.ToArray())));
        var envio = await resposta.LerAsync<EnvioResponse>();
        var lista = await (await http.GetAsync(rota)).LerAsync<Pagina<FotoResponse>>();

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        Assert.Equal("falsa.jpg", Assert.Single(envio.Recusadas).Nome);
        var foto = Assert.Single(lista.Itens);
        Assert.Equal("boa.jpg", foto.NomeOriginal);

        using var anonimo = new HttpClient();
        using var miniatura = SKBitmap.Decode(await anonimo.GetByteArrayAsync(foto.UrlMiniatura));
        using var visualizacao = SKBitmap.Decode(await anonimo.GetByteArrayAsync(foto.UrlVisualizacao));
        Assert.Equal(400, miniatura.Width);
        Assert.Equal(900, visualizacao.Width);
        var semAssinatura = await anonimo.GetAsync(foto.UrlVisualizacao.Split('?')[0]);
        Assert.Equal(HttpStatusCode.Forbidden, semAssinatura.StatusCode);

        var link = await (await http.GetAsync($"{rota}/{foto.Id}/original")).LerAsync<UrlTemporariaResponse>();
        var download = await anonimo.GetAsync(link.Url);
        Assert.Equal(original, await download.Content.ReadAsByteArrayAsync());
        Assert.Equal($"{foto.Id:N}.jpg", download.Content.Headers.ContentDisposition?.FileName?.Trim('"'));
    }

    [Fact]
    public async Task Excluir_a_foto_apaga_os_arquivos()
    {
        var (http, rota, _) = await EventoAsync();
        var envio = await (await http.PostAsync(rota, Lote(("a.jpg", Jpeg())))).LerAsync<EnvioResponse>();
        var foto = envio.Aceitas[0];

        var exclusao = await http.DeleteAsync($"{rota}/{foto.Id}");

        using var anonimo = new HttpClient();
        Assert.Equal(HttpStatusCode.NoContent, exclusao.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await anonimo.GetAsync(foto.UrlMiniatura)).StatusCode);
    }

    [Fact]
    public async Task Excluir_o_evento_apaga_os_arquivos_das_fotos()
    {
        var (http, rota, eventoId) = await EventoAsync();
        var envio = await (await http.PostAsync(rota, Lote(("a.jpg", Jpeg())))).LerAsync<EnvioResponse>();

        var exclusao = await http.DeleteAsync($"/api/eventos/{eventoId}");

        using var anonimo = new HttpClient();
        Assert.Equal(HttpStatusCode.NoContent, exclusao.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await anonimo.GetAsync(envio.Aceitas[0].UrlVisualizacao)).StatusCode);
    }

    [Fact]
    public async Task Outro_fotografo_nao_alcanca_as_fotos()
    {
        var (dona, rota, _) = await EventoAsync();
        var envio = await (await dona.PostAsync(rota, Lote(("a.jpg", Jpeg())))).LerAsync<EnvioResponse>();
        var (outro, rotaDoOutro, _) = await EventoAsync();
        var fotoId = envio.Aceitas[0].Id;

        Assert.Equal(HttpStatusCode.NotFound, (await outro.GetAsync(rota)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await outro.PostAsync(rota, Lote(("b.jpg", Jpeg())))).StatusCode);
        // o id de uma foto alheia não funciona dentro do próprio evento
        Assert.Equal(HttpStatusCode.NotFound, (await outro.GetAsync($"{rotaDoOutro}/{fotoId}/original")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await outro.DeleteAsync($"{rotaDoOutro}/{fotoId}")).StatusCode);
    }

    [Fact]
    public async Task Sem_token_nao_envia()
    {
        var (_, rota, _) = await EventoAsync();

        var resposta = await api.CreateClient().PostAsync(rota, Lote(("a.jpg", Jpeg())));

        Assert.Equal(HttpStatusCode.Unauthorized, resposta.StatusCode);
    }

    [Fact]
    public async Task Recusa_lote_grande_demais_ou_vazio()
    {
        var (http, rota, _) = await EventoAsync();
        var pequena = Jpeg(10, 10);
        var muitas = Enumerable.Range(0, LimitesDeUpload.ArquivosPorLote + 1).Select(i => ($"{i}.jpg", pequena)).ToArray();

        var demais = await http.PostAsync(rota, Lote(muitas));
        var vazio = await http.PostAsync(rota, new MultipartFormDataContent { { new StringContent("x"), "outro" } });

        Assert.Equal(HttpStatusCode.UnprocessableEntity, demais.StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, vazio.StatusCode);
    }
}
