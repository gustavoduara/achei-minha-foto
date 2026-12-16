using AcheiMinhaFoto.Application.Comum;
using AcheiMinhaFoto.Application.Indexacao;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace AcheiMinhaFoto.Infrastructure.Mensageria;

/// <summary>De tempos em tempos, recoloca na fila as fotos que ficaram paradas (ADR 16).</summary>
public sealed class VarreduraDeRecuperacao(
    IServiceScopeFactory escopos,
    IOptions<RabbitMqOptions> opcoes,
    ILogger<VarreduraDeRecuperacao> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken parada)
    {
        using var relogio = new PeriodicTimer(TimeSpan.FromSeconds(opcoes.Value.IntervaloDaVarreduraEmSegundos));
        try
        {
            do
            {
                await VarrerAsync(parada);
            }
            while (await relogio.WaitForNextTickAsync(parada));
        }
        catch (OperationCanceledException) when (parada.IsCancellationRequested)
        {
            // desligando
        }
    }

    private async Task VarrerAsync(CancellationToken parada)
    {
        var correlacao = Correlacao.Definir();
        using var escopoDeLog = log.BeginScope(new Dictionary<string, object> { [Correlacao.Propriedade] = correlacao });
        try
        {
            await using var escopo = escopos.CreateAsyncScope();
            await escopo.ServiceProvider.GetRequiredService<RecuperadorDeFotos>().RecuperarAsync(parada);
        }
        catch (Exception erro) when (erro is not OperationCanceledException)
        {
            // um erro numa varredura não pode matar as próximas
            log.LogWarning(erro, "A varredura de recuperação falhou; tenta de novo no próximo ciclo.");
        }
    }
}
