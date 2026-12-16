using AcheiMinhaFoto.Application.Comum;
using AcheiMinhaFoto.Infrastructure.Ia;

namespace AcheiMinhaFoto.UnitTests.Application;

public class CorrelacaoTests
{
    [Theory]
    [InlineData("abcdef12")]
    [InlineData("4bf92f35.77b3-4da6_a3ce")]
    public void Aproveita_um_identificador_bem_formado(string recebido) => Assert.Equal(recebido, Correlacao.Definir(recebido));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("curto")]
    [InlineData("com espaco no meio")]
    [InlineData("linha\n{\"falsa\":1}")]
    [InlineData("acentuação-nao-vale")]
    public void Troca_o_que_nao_e_seguro_escrever_em_log(string? recebido)
    {
        var usado = Correlacao.Definir(recebido);

        Assert.NotEqual(recebido, usado);
        Assert.True(Correlacao.Aceitavel(usado));
        Assert.Equal(usado, Correlacao.Atual);
    }

    [Fact]
    public void Recusa_identificador_longo_demais() => Assert.False(Correlacao.Aceitavel(new string('a', 65)));

    private sealed class Capturar : HttpMessageHandler
    {
        public string? Visto { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Visto = request.Headers.TryGetValues(Correlacao.Cabecalho, out var valores) ? valores.Single() : null;
            return Task.FromResult(new HttpResponseMessage());
        }
    }

    [Fact]
    public async Task Leva_o_identificador_nas_chamadas_a_ia()
    {
        var destino = new Capturar();
        using var http = new HttpClient(new CorrelacaoHandler { InnerHandler = destino });
        var id = Correlacao.Definir("operacao-123");

        await http.GetAsync("http://ia.test/v1/indexar");

        Assert.Equal(id, destino.Visto);
    }
}
