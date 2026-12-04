using Amazon.S3;
using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Containers;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Testcontainers.PostgreSql;

namespace AcheiMinhaFoto.IntegrationTests;

/// <summary>Sobe a API em memória contra um PostgreSQL real e descartável.</summary>
public sealed class ApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    public const string AdminEmail = "admin@exemplo.test";
    public const string AdminSenha = "senha-do-admin-de-teste";

    // mesma imagem do compose
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("pgvector/pgvector:pg17@sha256:b513c48566e4777cd3370451400000c78eda6a08131d68f4c31d4a76f27bd8fd").Build();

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
    }

    public async Task InitializeAsync()
    {
        await Task.WhenAll(_postgres.StartAsync(), _minio.StartAsync());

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
    }
}

[CollectionDefinition(Nome)]
public sealed class ApiCollection : ICollectionFixture<ApiFactory>
{
    public const string Nome = "api";
}
