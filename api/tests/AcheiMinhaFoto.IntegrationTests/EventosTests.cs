using System.Net;
using System.Net.Http.Json;
using AcheiMinhaFoto.Application.Abstracoes;
using AcheiMinhaFoto.Application.Autenticacao;
using AcheiMinhaFoto.Application.Eventos;
using AcheiMinhaFoto.Domain.Eventos;
using AcheiMinhaFoto.Domain.Usuarios;

namespace AcheiMinhaFoto.IntegrationTests;

[Collection(ApiCollection.Nome)]
public class EventosTests(ApiFactory api)
{
    private static readonly EventoRequest Pedido = new("Formatura", new DateOnly(2026, 12, 10), 12.50m, "Salão");

    private async Task<HttpClient> FotografoAsync()
    {
        var http = api.CreateClient();
        return http.Autenticar(await http.CadastrarAsync());
    }

    private static async Task<EventoResponse> CriarAsync(HttpClient http)
    {
        var resposta = await http.PostAsJsonAsync("/api/eventos", Pedido, Cliente.Json);
        Assert.Equal(HttpStatusCode.Created, resposta.StatusCode);
        return await resposta.LerAsync<EventoResponse>();
    }

    [Fact]
    public async Task Ciclo_completo_de_um_evento()
    {
        var http = await FotografoAsync();
        var criado = await CriarAsync(http);

        var alterado = await http.PutAsJsonAsync($"/api/eventos/{criado.Id}", Pedido with { Nome = "Baile" }, Cliente.Json);
        var publicado = await http.PostAsync($"/api/eventos/{criado.Id}/publicar", null);
        var exclusao = await http.DeleteAsync($"/api/eventos/{criado.Id}");
        var encerrado = await http.PostAsync($"/api/eventos/{criado.Id}/encerrar", null);

        Assert.Equal("Baile", (await alterado.LerAsync<EventoResponse>()).Nome);
        Assert.Equal(StatusEvento.Publicado, (await publicado.LerAsync<EventoResponse>()).Status);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, exclusao.StatusCode);
        Assert.Equal(StatusEvento.Encerrado, (await encerrado.LerAsync<EventoResponse>()).Status);
    }

    [Fact]
    public async Task Rascunho_pode_ser_excluido()
    {
        var http = await FotografoAsync();
        var criado = await CriarAsync(http);

        var exclusao = await http.DeleteAsync($"/api/eventos/{criado.Id}");
        var consulta = await http.GetAsync($"/api/eventos/{criado.Id}");

        Assert.Equal(HttpStatusCode.NoContent, exclusao.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, consulta.StatusCode);
    }

    [Fact]
    public async Task Um_fotografo_nao_acessa_o_evento_de_outro()
    {
        var dono = await FotografoAsync();
        var outro = await FotografoAsync();
        var evento = await CriarAsync(dono);

        var leitura = await outro.GetAsync($"/api/eventos/{evento.Id}");
        var escrita = await outro.PutAsJsonAsync($"/api/eventos/{evento.Id}", Pedido, Cliente.Json);
        var lista = await (await outro.GetAsync("/api/eventos")).LerAsync<Pagina<EventoResponse>>();

        Assert.Equal(HttpStatusCode.NotFound, leitura.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, escrita.StatusCode);
        Assert.Equal(0, lista.Total);
    }

    [Fact]
    public async Task Admin_acessa_o_evento_de_qualquer_fotografo()
    {
        var evento = await CriarAsync(await FotografoAsync());
        var http = api.CreateClient();
        var login = await http.PostAsJsonAsync("/api/auth/login", new LoginRequest(ApiFactory.AdminEmail, ApiFactory.AdminSenha));
        http.Autenticar(await login.LerAsync<TokensResponse>());

        var resposta = await http.GetAsync($"/api/eventos/{evento.Id}");

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
    }

    [Fact]
    public async Task Convidado_recebe_403()
    {
        var http = api.CreateClient();
        http.Autenticar(await http.CadastrarAsync(Perfil.Convidado));

        var resposta = await http.GetAsync("/api/eventos");

        Assert.Equal(HttpStatusCode.Forbidden, resposta.StatusCode);
    }

    [Fact]
    public async Task Sem_token_recebe_401()
    {
        var resposta = await api.CreateClient().GetAsync("/api/eventos");

        Assert.Equal(HttpStatusCode.Unauthorized, resposta.StatusCode);
    }

    [Fact]
    public async Task Dados_invalidos_voltam_como_problemdetails_com_os_campos()
    {
        var http = await FotografoAsync();

        var resposta = await http.PostAsJsonAsync("/api/eventos", Pedido with { Nome = "", PrecoPorFoto = 0 }, Cliente.Json);
        var corpo = await resposta.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
        Assert.Contains("\"Nome\"", corpo);
        Assert.Contains("\"PrecoPorFoto\"", corpo);
    }
}
