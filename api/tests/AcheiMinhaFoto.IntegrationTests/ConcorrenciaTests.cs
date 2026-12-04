using System.Net;
using System.Net.Http.Json;
using AcheiMinhaFoto.Application.Autenticacao;
using AcheiMinhaFoto.Domain.Usuarios;

namespace AcheiMinhaFoto.IntegrationTests;

[Collection(ApiCollection.Nome)]
public class ConcorrenciaTests(ApiFactory api)
{
    [Fact]
    public async Task Cadastros_simultaneos_com_o_mesmo_email_criam_uma_conta_so()
    {
        var http = api.CreateClient();
        var cadastro = new CadastroRequest("Ana", Cliente.NovoEmail(), Cliente.Senha, Perfil.Fotografo);

        var respostas = await Task.WhenAll(Enumerable.Range(0, 8)
            .Select(_ => http.PostAsJsonAsync("/api/auth/cadastro", cadastro, Cliente.Json)));

        Assert.Single(respostas, r => r.StatusCode == HttpStatusCode.Created);
        Assert.All(respostas.Where(r => r.StatusCode != HttpStatusCode.Created),
            r => Assert.Equal(HttpStatusCode.Conflict, r.StatusCode));
    }
}
