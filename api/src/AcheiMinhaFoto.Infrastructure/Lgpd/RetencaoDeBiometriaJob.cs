using System.ComponentModel.DataAnnotations;
using AcheiMinhaFoto.Application.Lgpd;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace AcheiMinhaFoto.Infrastructure.Lgpd;

public class LgpdOptions
{
    public const string Secao = "Lgpd";

    /// <summary>De quanto em quanto tempo procurar eventos com a retenção vencida.</summary>
    [Range(1, 24 * 60)]
    public int IntervaloDaRetencaoEmMinutos { get; set; } = 60;
}

/// <summary>Executa a exclusão dos rostos vencidos ao subir e depois a cada intervalo (ADR 17).</summary>
public sealed class RetencaoDeBiometriaJob(
    IServiceScopeFactory escopos,
    IOptions<LgpdOptions> opcoes,
    ILogger<RetencaoDeBiometriaJob> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken parada)
    {
        using var relogio = new PeriodicTimer(TimeSpan.FromMinutes(opcoes.Value.IntervaloDaRetencaoEmMinutos));
        try
        {
            do
            {
                await ExecutarAsync(parada);
            }
            while (await relogio.WaitForNextTickAsync(parada));
        }
        catch (OperationCanceledException) when (parada.IsCancellationRequested)
        {
            // desligando
        }
    }

    private async Task ExecutarAsync(CancellationToken parada)
    {
        try
        {
            await using var escopo = escopos.CreateAsyncScope();
            await escopo.ServiceProvider.GetRequiredService<RetencaoDeBiometriaService>().ExecutarAsync(parada);
        }
        catch (Exception erro) when (erro is not OperationCanceledException)
        {
            // uma execução com problema não pode derrubar as próximas
            log.LogWarning(erro, "A exclusão dos rostos vencidos falhou; tenta de novo no próximo ciclo.");
        }
    }
}
