using AcheiMinhaFoto.Application.Pedidos;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace AcheiMinhaFoto.Infrastructure.Pagamentos;

/// <summary>Confere os pedidos vencidos ao subir e depois a cada poucos minutos.</summary>
public sealed class PedidosVencidosJob(IServiceScopeFactory escopos, ILogger<PedidosVencidosJob> log) : BackgroundService
{
    private static readonly TimeSpan Intervalo = TimeSpan.FromMinutes(5);

    protected override async Task ExecuteAsync(CancellationToken parada)
    {
        using var relogio = new PeriodicTimer(Intervalo);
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
            await escopo.ServiceProvider.GetRequiredService<PedidosVencidosService>().ExecutarAsync(parada);
        }
        catch (Exception erro) when (!parada.IsCancellationRequested)
        {
            log.LogWarning(erro, "A conferência dos pedidos vencidos falhou; tenta de novo no próximo ciclo.");
        }
    }
}
