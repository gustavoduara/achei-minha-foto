using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using AcheiMinhaFoto.Application.Autenticacao;
using AcheiMinhaFoto.Domain.Usuarios;

namespace AcheiMinhaFoto.IntegrationTests;

internal static class Cliente
{
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    public const string Senha = "senha-bem-longa-123";

    public static string NovoEmail() => $"{Guid.NewGuid():N}@exemplo.test";

    public static async Task<T> LerAsync<T>(this HttpResponseMessage resposta) =>
        (await resposta.Content.ReadFromJsonAsync<T>(Json))!;

    public static async Task<TokensResponse> CadastrarAsync(this HttpClient http, Perfil perfil = Perfil.Fotografo)
    {
        var resposta = await http.PostAsJsonAsync("/api/auth/cadastro",
            new CadastroRequest("Pessoa de Teste", NovoEmail(), Senha, perfil), Json);
        resposta.EnsureSuccessStatusCode();
        return await resposta.LerAsync<TokensResponse>();
    }

    public static HttpClient Autenticar(this HttpClient http, TokensResponse sessao)
    {
        http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", sessao.AccessToken);
        return http;
    }
}
