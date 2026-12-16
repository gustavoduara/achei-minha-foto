using System.Net;
using AcheiMinhaFoto.Api.Observabilidade;
using AcheiMinhaFoto.Api.Seguranca;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using OpenTelemetry.Metrics;
using OpenTelemetry.Trace;

namespace AcheiMinhaFoto.IntegrationTests;

/// <summary>Registros que dependem de configuração. Não precisam de banco nem de fila.</summary>
public class ConfiguracaoDaApiTests
{
    private static IConfiguration Configuracao(string chave, string? valor) =>
        new ConfigurationBuilder().AddInMemoryCollection([new(chave, valor)]).Build();

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void Sem_coletor_nao_liga_a_telemetria(string? destino)
    {
        var services = new ServiceCollection().AddTelemetria(Configuracao(TelemetriaSetup.Destino, destino));

        Assert.Empty(services);
    }

    [Fact]
    public void Com_coletor_liga_traces_e_metricas()
    {
        var services = new ServiceCollection()
            .AddTelemetria(Configuracao(TelemetriaSetup.Destino, "http://coletor.test:4317"));
        services.AddLogging();

        using var provedor = services.BuildServiceProvider();

        Assert.NotNull(provedor.GetService<TracerProvider>());
        Assert.NotNull(provedor.GetService<MeterProvider>());
    }

    [Fact]
    public void So_confia_no_cabecalho_dos_proxies_listados()
    {
        var services = new ServiceCollection().AddProxyConfiavel(Configuracao("Proxy:Confiaveis:0", " 10.0.0.7 "));
        services.AddLogging();

        using var provedor = services.BuildServiceProvider();
        var opcoes = provedor.GetRequiredService<IOptions<ForwardedHeadersOptions>>().Value;

        Assert.Equal([IPAddress.Parse("10.0.0.7")], opcoes.KnownProxies);
        Assert.Empty(opcoes.KnownIPNetworks);
    }

    [Fact]
    public void Ip_de_proxy_invalido_derruba_a_subida()
    {
        var services = new ServiceCollection().AddProxyConfiavel(Configuracao("Proxy:Confiaveis:0", "qualquer"));
        services.AddLogging();

        using var provedor = services.BuildServiceProvider();

        var erro = Assert.Throws<InvalidOperationException>(() => provedor.GetRequiredService<IOptions<ForwardedHeadersOptions>>().Value);
        Assert.Contains("qualquer", erro.Message);
    }
}
