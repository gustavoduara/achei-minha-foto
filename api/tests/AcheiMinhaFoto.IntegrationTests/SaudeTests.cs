using System.Net;

namespace AcheiMinhaFoto.IntegrationTests;

[Collection(ApiCollection.Nome)]
public class SaudeTests(ApiFactory api)
{
    [Theory]
    [InlineData("/saude/viva")]
    [InlineData("/saude/pronta")]
    public async Task Responde_sem_autenticacao(string rota)
    {
        var resposta = await api.CreateClient().GetAsync(rota);

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
    }
}
