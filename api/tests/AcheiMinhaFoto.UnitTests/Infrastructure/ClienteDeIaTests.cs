using System.Net;
using System.Text;
using AcheiMinhaFoto.Application.Indexacao;
using AcheiMinhaFoto.Infrastructure.Ia;

namespace AcheiMinhaFoto.UnitTests.Infrastructure;

public class ClienteDeIaTests
{
    private static readonly CancellationToken Ct = CancellationToken.None;
    private static readonly Guid Evento = Guid.NewGuid();
    private static readonly Guid Foto = Guid.NewGuid();

    private sealed class Manipulador(Func<HttpRequestMessage, Task<HttpResponseMessage>> responder) : HttpMessageHandler
    {
        public List<(HttpMethod Metodo, string Caminho, string Corpo)> Pedidos { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage pedido, CancellationToken ct)
        {
            var corpo = pedido.Content is null ? "" : await pedido.Content.ReadAsStringAsync(ct);
            Pedidos.Add((pedido.Method, pedido.RequestUri!.AbsolutePath, corpo));
            return await responder(pedido);
        }
    }

    private static HttpResponseMessage Json(HttpStatusCode codigo, string json) =>
        new(codigo) { Content = new StringContent(json, Encoding.UTF8, "application/json") };

    private static (ClienteDeIa Cliente, Manipulador Manipulador) Criar(Func<HttpRequestMessage, Task<HttpResponseMessage>> responder)
    {
        var manipulador = new Manipulador(responder);
        return (new ClienteDeIa(new HttpClient(manipulador) { BaseAddress = new Uri("http://ia:8000/") }), manipulador);
    }

    [Fact]
    public async Task Envia_os_ids_e_a_imagem_como_multipart()
    {
        var (cliente, manipulador) = Criar(_ => Task.FromResult(Json(HttpStatusCode.OK, """{"rostos_detectados":3,"rostos_indexados":2}""")));

        var resultado = await cliente.IndexarAsync(Evento, Foto, [1, 2, 3], "image/jpeg", Ct);

        Assert.Equal(new ResultadoDaIndexacao(3, 2), resultado);
        var pedido = Assert.Single(manipulador.Pedidos);
        Assert.Equal((HttpMethod.Post, "/v1/indexar"), (pedido.Metodo, pedido.Caminho));
        Assert.Contains(Evento.ToString(), pedido.Corpo);
        Assert.Contains(Foto.ToString(), pedido.Corpo);
        Assert.Contains("name=imagem", pedido.Corpo);
        Assert.Contains("image/jpeg", pedido.Corpo);
    }

    [Theory]
    [InlineData(HttpStatusCode.UnprocessableEntity)]
    [InlineData(HttpStatusCode.BadRequest)]
    [InlineData(HttpStatusCode.RequestEntityTooLarge)]
    public async Task Imagem_recusada_pela_ia_e_falha_permanente_com_o_motivo(HttpStatusCode codigo)
    {
        var (cliente, _) = Criar(_ => Task.FromResult(Json(codigo, """{"title":"O arquivo não é uma imagem válida.","codigo":"imagem_invalida"}""")));

        var erro = await Assert.ThrowsAsync<FalhaPermanenteException>(() => cliente.IndexarAsync(Evento, Foto, [1], "image/jpeg", Ct));

        Assert.Equal("O arquivo não é uma imagem válida.", erro.Message);
    }

    [Fact]
    public async Task Corpo_que_nao_e_json_usa_a_mensagem_padrao()
    {
        var (cliente, _) = Criar(_ => Task.FromResult(new HttpResponseMessage(HttpStatusCode.UnprocessableEntity) { Content = new StringContent("erro") }));

        var erro = await Assert.ThrowsAsync<FalhaPermanenteException>(() => cliente.IndexarAsync(Evento, Foto, [1], "image/jpeg", Ct));

        Assert.Contains("422", erro.Message);
    }

    [Theory]
    [InlineData(HttpStatusCode.InternalServerError)]
    [InlineData(HttpStatusCode.BadGateway)]
    [InlineData(HttpStatusCode.ServiceUnavailable)]
    [InlineData(HttpStatusCode.Unauthorized)]
    [InlineData(HttpStatusCode.TooManyRequests)]
    public async Task Erros_do_servidor_ou_de_configuracao_sao_temporarios(HttpStatusCode codigo)
    {
        var (cliente, _) = Criar(_ => Task.FromResult(new HttpResponseMessage(codigo)));

        await Assert.ThrowsAsync<FalhaTemporariaException>(() => cliente.IndexarAsync(Evento, Foto, [1], "image/jpeg", Ct));
    }

    [Fact]
    public async Task Servico_inalcancavel_e_falha_temporaria()
    {
        var (cliente, _) = Criar(_ => throw new HttpRequestException("connection refused"));

        await Assert.ThrowsAsync<FalhaTemporariaException>(() => cliente.IndexarAsync(Evento, Foto, [1], "image/jpeg", Ct));
    }

    [Fact]
    public async Task Tempo_esgotado_e_falha_temporaria()
    {
        var (cliente, _) = Criar(_ => throw new TaskCanceledException("timeout"));

        await Assert.ThrowsAsync<FalhaTemporariaException>(() => cliente.IndexarAsync(Evento, Foto, [1], "image/jpeg", Ct));
    }

    [Fact]
    public async Task Cancelamento_pedido_pelo_chamador_nao_vira_falha()
    {
        using var origem = new CancellationTokenSource();
        await origem.CancelAsync();
        var (cliente, _) = Criar(_ => throw new TaskCanceledException());

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => cliente.IndexarAsync(Evento, Foto, [1], "image/jpeg", origem.Token));
    }

    [Fact]
    public async Task Exclui_os_rostos_de_uma_foto_e_de_um_evento()
    {
        var (cliente, manipulador) = Criar(_ => Task.FromResult(Json(HttpStatusCode.OK, """{"rostos_removidos":2}""")));

        await cliente.ExcluirFotoAsync(Evento, Foto, Ct);
        await cliente.ExcluirEventoAsync(Evento, Ct);

        Assert.Equal(
            [$"/v1/eventos/{Evento}/fotos/{Foto}/rostos", $"/v1/eventos/{Evento}/rostos"],
            manipulador.Pedidos.Select(p => p.Caminho));
        Assert.All(manipulador.Pedidos, p => Assert.Equal(HttpMethod.Delete, p.Metodo));
    }

    [Fact]
    public async Task Falha_ao_excluir_e_temporaria()
    {
        var (cliente, _) = Criar(_ => Task.FromResult(new HttpResponseMessage(HttpStatusCode.InternalServerError)));

        await Assert.ThrowsAsync<FalhaTemporariaException>(() => cliente.ExcluirEventoAsync(Evento, Ct));
    }
}
