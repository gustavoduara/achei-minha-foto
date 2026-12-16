using System.Net;
using AcheiMinhaFoto.Infrastructure.Ia;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace AcheiMinhaFoto.UnitTests.Infrastructure;

public class IaHealthCheckTests
{
    private sealed class Fabrica(Func<HttpResponseMessage> responder) : IHttpClientFactory
    {
        private sealed class Manipulador(Func<HttpResponseMessage> responder) : HttpMessageHandler
        {
            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
                Task.FromResult(responder());
        }

        public HttpClient CreateClient(string name) => new(new Manipulador(responder)) { BaseAddress = new Uri("http://ia.test/") };
    }

    private static async Task<HealthStatus> VerificarAsync(Func<HttpResponseMessage> responder)
    {
        var verificacao = new IaHealthCheck(new Fabrica(responder));
        var contexto = new HealthCheckContext
        {
            Registration = new HealthCheckRegistration("ia", verificacao, HealthStatus.Degraded, null),
        };
        return (await verificacao.CheckHealthAsync(contexto)).Status;
    }

    [Fact]
    public async Task Pronta_quando_o_servico_responde_200() =>
        Assert.Equal(HealthStatus.Healthy, await VerificarAsync(() => new HttpResponseMessage(HttpStatusCode.OK)));

    [Fact]
    public async Task Degradada_quando_o_servico_nao_esta_pronto_ou_nao_responde()
    {
        Assert.Equal(HealthStatus.Degraded, await VerificarAsync(() => new HttpResponseMessage(HttpStatusCode.ServiceUnavailable)));
        Assert.Equal(HealthStatus.Degraded, await VerificarAsync(() => throw new HttpRequestException("recusado")));
        Assert.Equal(HealthStatus.Degraded, await VerificarAsync(() => throw new TaskCanceledException("tempo esgotado")));
    }
}
