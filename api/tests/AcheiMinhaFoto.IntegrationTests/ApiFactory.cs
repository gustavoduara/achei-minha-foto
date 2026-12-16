using Amazon.S3;
using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Containers;
using AcheiMinhaFoto.Application.Indexacao;
using AcheiMinhaFoto.Infrastructure.Ia;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Testcontainers.PostgreSql;
using Testcontainers.RabbitMq;

namespace AcheiMinhaFoto.IntegrationTests;

/// <summary>Sobe a API em memória contra um PostgreSQL real e descartável.</summary>
public sealed class ApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    public const string AdminEmail = "admin@exemplo.test";
    public const string AdminSenha = "senha-do-admin-de-teste";

    // mesma imagem do compose
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("pgvector/pgvector:pg17@sha256:b513c48566e4777cd3370451400000c78eda6a08131d68f4c31d4a76f27bd8fd").Build();

    private static readonly int PortaDaFila = PortaLivre();

    private static int PortaLivre()
    {
        var escuta = new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback, 0);
        escuta.Start();
        var porta = ((System.Net.IPEndPoint)escuta.LocalEndpoint).Port;
        escuta.Stop();
        return porta;
    }

    // mesma imagem do compose
    private readonly RabbitMqContainer _rabbit = new RabbitMqBuilder("rabbitmq:4-management-alpine@sha256:74a59d9520d8b80f11871ba942e8a63645050b6500b5b74c22475c91ac4ad089")
        // porta fixa: o teste de reinício para e religa o contêiner, e uma porta aleatória mudaria
        .WithPortBinding(PortaDaFila, 5672)
        .WithUsername("fila-de-teste").WithPassword("senha-da-fila-de-teste").Build();

    /// <summary>A IA dos testes: sempre disponível, com falhas que cada teste liga e desliga por evento.</summary>
    public IaDeTeste Ia { get; } = new();

    /// <summary>Esperas curtas para que os testes de retentativa não demorem.</summary>
    public const int EsperaDeRetentativaEmSegundos = 1;

    private const string ChaveMinio = "teste";
    private const string SegredoMinio = "segredo-de-teste-123";

    private readonly IContainer _minio = new ContainerBuilder("cgr.dev/chainguard/minio:latest@sha256:33c0bd052ced5ed23feb802e08c43dc241129ceeccec4182be87fdfb7cccfcf7")
        .WithCommand("server", "/data")
        .WithEnvironment("MINIO_ROOT_USER", ChaveMinio)
        .WithEnvironment("MINIO_ROOT_PASSWORD", SegredoMinio)
        .WithPortBinding(9000, assignRandomHostPort: true)
        .WithWaitStrategy(Wait.ForUnixContainer().UntilCommandIsCompleted("mc", "ready", "local"))
        .Build();

    private string EnderecoMinio => $"http://{_minio.Hostname}:{_minio.GetMappedPublicPort(9000)}";

    public const string SegredoDoWebhook = "segredo-do-webhook-usado-apenas-nos-testes-123456";

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:Postgres", _postgres.GetConnectionString());
        builder.UseSetting("Banco:AplicarMigrations", "true");
        builder.UseSetting("Armazenamento:Endpoint", EnderecoMinio);
        builder.UseSetting("Armazenamento:ChaveDeAcesso", ChaveMinio);
        builder.UseSetting("Armazenamento:ChaveSecreta", SegredoMinio);
        builder.UseSetting("Jwt:Chave", "chave-usada-apenas-nos-testes-automatizados");
        builder.UseSetting("AdminInicial:Email", AdminEmail);
        builder.UseSetting("AdminInicial:Senha", AdminSenha);
        builder.UseSetting("Serilog:MinimumLevel:Default", "Warning");
        // os testes fazem centenas de chamadas do mesmo "IP"; os testes de limite usam uma factory própria
        builder.UseSetting("Limites:PublicoPorMinuto", "100000");
        builder.UseSetting("Limites:AutenticacaoPorMinuto", "100000");
        builder.UseSetting("Limites:PedidosPorMinuto", "100000");
        builder.UseSetting("Limites:GlobalPorMinuto", "100000");
        builder.UseSetting("Pagamento:SegredoDoWebhook", SegredoDoWebhook);
        builder.UseSetting("Ia:Url", "http://ia.invalido.test");
        builder.UseSetting("Ia:ChaveApi", "chave-da-ia-usada-apenas-nos-testes-123456");
        builder.UseSetting("RabbitMq:Host", _rabbit.Hostname);
        builder.UseSetting("RabbitMq:Porta", PortaDaFila.ToString());
        builder.UseSetting("RabbitMq:Usuario", "fila-de-teste");
        builder.UseSetting("RabbitMq:Senha", "senha-da-fila-de-teste");
        for (var i = 0; i < 3; i++)
            builder.UseSetting($"RabbitMq:EsperasEmSegundos:{i}", EsperaDeRetentativaEmSegundos.ToString());

        builder.ConfigureTestServices(servicos =>
        {
            servicos.RemoveAll<IServicoDeIa>();
            servicos.AddSingleton<IServicoDeIa>(Ia);
            // a verificação de saúde também não deve sair para a rede
            servicos.AddHttpClient(IaHealthCheck.Cliente).ConfigurePrimaryHttpMessageHandler(() => new SaudeDaIaDeTeste(Ia));
        });
    }

    /// <summary>Reinicia o broker (a porta mapeada muda se não for fixa, então o contêiner é só parado e religado).</summary>
    public async Task ReiniciarFilaAsync()
    {
        await _rabbit.StopAsync();
        await _rabbit.StartAsync();
    }

    public async Task InitializeAsync()
    {
        await Task.WhenAll(_postgres.StartAsync(), _minio.StartAsync(), _rabbit.StartAsync());

        using var s3 = new AmazonS3Client(ChaveMinio, SegredoMinio,
            new AmazonS3Config { ServiceURL = EnderecoMinio, ForcePathStyle = true });
        foreach (var bucket in new[] { "originais", "miniaturas", "marca-dagua" })
            await s3.PutBucketAsync(bucket);
    }

    async Task IAsyncLifetime.DisposeAsync()
    {
        await DisposeAsync();
        await _postgres.DisposeAsync();
        await _minio.DisposeAsync();
        await _rabbit.DisposeAsync();
    }
}

[CollectionDefinition(Nome)]
public sealed class ApiCollection : ICollectionFixture<ApiFactory>
{
    public const string Nome = "api";
}
