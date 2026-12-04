using System.Net;
using System.Net.Http.Json;
using AcheiMinhaFoto.Application.Autenticacao;
using AcheiMinhaFoto.Domain.Usuarios;

namespace AcheiMinhaFoto.IntegrationTests;

[Collection(ApiCollection.Nome)]
public class AutenticacaoTests(ApiFactory api)
{
    private readonly HttpClient _http = api.CreateClient();

    [Fact]
    public async Task Cadastro_login_e_consulta_do_proprio_usuario()
    {
        var cadastro = await _http.CadastrarAsync();

        var login = await _http.PostAsJsonAsync("/api/auth/login", new LoginRequest(cadastro.Usuario.Email, Cliente.Senha));
        var sessao = await login.LerAsync<TokensResponse>();
        var eu = await _http.Autenticar(sessao).GetAsync("/api/auth/eu");

        Assert.Equal(cadastro.Usuario, await eu.LerAsync<UsuarioResponse>());
    }

    [Fact]
    public async Task Email_repetido_responde_409()
    {
        var cadastro = await _http.CadastrarAsync();

        var resposta = await _http.PostAsJsonAsync("/api/auth/cadastro",
            new CadastroRequest("Outra", cadastro.Usuario.Email.ToUpperInvariant(), Cliente.Senha, Perfil.Fotografo), Cliente.Json);

        Assert.Equal(HttpStatusCode.Conflict, resposta.StatusCode);
        Assert.Equal("application/problem+json", resposta.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task Nao_permite_se_cadastrar_como_admin()
    {
        var resposta = await _http.PostAsJsonAsync("/api/auth/cadastro",
            new CadastroRequest("Intruso", Cliente.NovoEmail(), Cliente.Senha, Perfil.Admin), Cliente.Json);

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
    }

    [Fact]
    public async Task Senha_errada_responde_401()
    {
        var cadastro = await _http.CadastrarAsync();

        var resposta = await _http.PostAsJsonAsync("/api/auth/login", new LoginRequest(cadastro.Usuario.Email, "senha-errada"));

        Assert.Equal(HttpStatusCode.Unauthorized, resposta.StatusCode);
    }

    [Fact]
    public async Task Refresh_token_so_vale_uma_vez_e_o_reuso_derruba_a_sessao()
    {
        var primeira = await _http.CadastrarAsync();

        var renovacao = await _http.PostAsJsonAsync("/api/auth/refresh", new RefreshRequest(primeira.RefreshToken));
        var segunda = await renovacao.LerAsync<TokensResponse>();
        var reuso = await _http.PostAsJsonAsync("/api/auth/refresh", new RefreshRequest(primeira.RefreshToken));
        var depois = await _http.PostAsJsonAsync("/api/auth/refresh", new RefreshRequest(segunda.RefreshToken));

        Assert.Equal(HttpStatusCode.OK, renovacao.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, reuso.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, depois.StatusCode);
    }

    [Fact]
    public async Task Renovacoes_simultaneas_do_mesmo_token_so_aceitam_uma()
    {
        var sessao = await _http.CadastrarAsync();
        var pedido = new RefreshRequest(sessao.RefreshToken);

        var respostas = await Task.WhenAll(Enumerable.Range(0, 8)
            .Select(_ => _http.PostAsJsonAsync("/api/auth/refresh", pedido)));

        Assert.Single(respostas, r => r.StatusCode == HttpStatusCode.OK);
    }

    [Fact]
    public async Task Logout_invalida_o_refresh_token()
    {
        var sessao = await _http.CadastrarAsync();

        var saida = await _http.PostAsJsonAsync("/api/auth/logout", new RefreshRequest(sessao.RefreshToken));
        var renovacao = await _http.PostAsJsonAsync("/api/auth/refresh", new RefreshRequest(sessao.RefreshToken));

        Assert.Equal(HttpStatusCode.NoContent, saida.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, renovacao.StatusCode);
    }

    [Fact]
    public async Task Token_adulterado_e_recusado()
    {
        var sessao = await _http.CadastrarAsync();
        var adulterado = sessao with { AccessToken = sessao.AccessToken[..^4] + "AAAA" };

        var resposta = await _http.Autenticar(adulterado).GetAsync("/api/auth/eu");

        Assert.Equal(HttpStatusCode.Unauthorized, resposta.StatusCode);
    }
}
