using Amazon.S3;
using Amazon.Runtime;
using Amazon.S3.Model;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;

namespace AcheiMinhaFoto.Infrastructure.Armazenamento;

internal sealed class ArmazenamentoHealthCheck(IOptions<ArmazenamentoOptions> opcoes) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken ct = default)
    {
        try
        {
            using var s3 = new AmazonS3Client(
                new BasicAWSCredentials(opcoes.Value.ChaveDeAcesso, opcoes.Value.ChaveSecreta),
                new AmazonS3Config
                {
                    ServiceURL = opcoes.Value.Endpoint,
                    ForcePathStyle = true,
                    Timeout = TimeSpan.FromSeconds(3),
                    MaxErrorRetry = 0,
                });
            await s3.ListObjectsV2Async(new ListObjectsV2Request { BucketName = opcoes.Value.BucketOriginais, MaxKeys = 1 }, ct);
            return HealthCheckResult.Healthy();
        }
        catch (Exception erro) when (erro is AmazonServiceException or HttpRequestException or TaskCanceledException)
        {
            return HealthCheckResult.Unhealthy("Armazenamento indisponível.", erro);
        }
    }
}
