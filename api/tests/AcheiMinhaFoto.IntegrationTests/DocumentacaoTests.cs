using Microsoft.AspNetCore.Hosting;

namespace AcheiMinhaFoto.IntegrationTests;

[Collection(ApiCollection.Nome)]
public class DocumentacaoTests(ApiFactory api)
{
    [Fact]
    public async Task Swagger_e_gerado_com_os_endpoints_e_o_esquema_de_autenticacao()
    {
        using var desenvolvimento = api.WithWebHostBuilder(b => b.UseEnvironment("Development"));

        var documento = await desenvolvimento.CreateClient().GetStringAsync("/swagger/v1/swagger.json");

        Assert.Contains("/api/auth/login", documento);
        Assert.Contains("/api/eventos/{id}", documento);
        Assert.Contains("\"Bearer\"", documento);
    }
}
