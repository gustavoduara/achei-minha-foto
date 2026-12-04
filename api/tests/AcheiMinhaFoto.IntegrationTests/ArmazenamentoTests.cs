using System.Net;
using System.Text;
using AcheiMinhaFoto.Application.Abstracoes;
using Microsoft.Extensions.DependencyInjection;

namespace AcheiMinhaFoto.IntegrationTests;

[Collection(ApiCollection.Nome)]
public class ArmazenamentoTests(ApiFactory api)
{
    private static readonly CancellationToken Ct = CancellationToken.None;

    private IArmazenamento Armazenamento => api.Services.GetRequiredService<IArmazenamento>();

    private async Task<string> EnviarAsync(string texto)
    {
        var chave = $"teste/{Guid.NewGuid():N}.txt";
        using var conteudo = new MemoryStream(Encoding.UTF8.GetBytes(texto));
        await Armazenamento.EnviarAsync(Repositorio.Originais, chave, conteudo, "text/plain", Ct);
        return chave;
    }

    [Fact]
    public async Task So_a_url_assinada_da_acesso_ao_arquivo()
    {
        var chave = await EnviarAsync("segredo");
        var url = Armazenamento.GerarUrlTemporaria(Repositorio.Originais, chave, TimeSpan.FromMinutes(5));
        using var http = new HttpClient();

        var semAssinatura = await http.GetAsync(url.Split('?')[0]);
        var comAssinatura = await http.GetStringAsync(url);

        Assert.Equal(HttpStatusCode.Forbidden, semAssinatura.StatusCode);
        Assert.Equal("segredo", comAssinatura);
    }

    [Fact]
    public async Task Url_expirada_e_recusada()
    {
        var chave = await EnviarAsync("segredo");
        var url = Armazenamento.GerarUrlTemporaria(Repositorio.Originais, chave, TimeSpan.FromSeconds(1));
        await Task.Delay(TimeSpan.FromSeconds(3));
        using var http = new HttpClient();

        var resposta = await http.GetAsync(url);

        Assert.Equal(HttpStatusCode.Forbidden, resposta.StatusCode);
    }

    [Fact]
    public async Task Excluir_remove_o_arquivo()
    {
        var chave = await EnviarAsync("temporario");

        await Armazenamento.ExcluirAsync(Repositorio.Originais, chave, Ct);
        await Armazenamento.ExcluirAsync(Repositorio.Originais, chave, Ct);
        using var http = new HttpClient();
        var resposta = await http.GetAsync(Armazenamento.GerarUrlTemporaria(Repositorio.Originais, chave, TimeSpan.FromMinutes(1)));

        Assert.Equal(HttpStatusCode.NotFound, resposta.StatusCode);
    }
}
