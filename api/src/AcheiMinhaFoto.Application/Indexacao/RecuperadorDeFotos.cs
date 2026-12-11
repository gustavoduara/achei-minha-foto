using AcheiMinhaFoto.Application.Abstracoes;
using Microsoft.Extensions.Logging;

namespace AcheiMinhaFoto.Application.Indexacao;

/// <summary>
/// Recoloca na fila as fotos que ficaram para trás: a publicação falhou, a fila foi perdida ou a
/// API caiu no meio do processamento. É o que garante que nenhuma foto se perde (ADR 16).
/// </summary>
public class RecuperadorDeFotos(
    IFotoRepository fotos,
    IUnidadeDeTrabalho unidade,
    IFilaDeIndexacao fila,
    TimeProvider relogio,
    ILogger<RecuperadorDeFotos> log)
{
    public static readonly TimeSpan EsperaDePendente = TimeSpan.FromMinutes(1);
    public static readonly TimeSpan EsperaDeProcessamento = TimeSpan.FromMinutes(10);
    public const int FotosPorVarredura = 200;

    /// <returns>Quantas fotos foram republicadas.</returns>
    public async Task<int> RecuperarAsync(CancellationToken ct)
    {
        var agora = relogio.GetUtcNow();
        var paradas = await fotos.ListarParaRecuperacaoAsync(
            agora - EsperaDePendente, agora - EsperaDeProcessamento, FotosPorVarredura, ct);

        var republicadas = 0;
        foreach (var foto in paradas)
        {
            try
            {
                await fila.PublicarAsync(new MensagemDeIndexacao(foto.Id, foto.EventoId), ct);
                // renovar a data impede que a próxima varredura publique a mesma foto outra vez
                foto.RenovarEspera(agora);
                await unidade.SalvarAsync(ct);
                republicadas++;
            }
            catch (Exception erro) when (erro is not OperationCanceledException)
            {
                // sem broker não há o que fazer agora; a próxima varredura tenta de novo
                log.LogWarning(erro, "Não foi possível republicar a foto {FotoId}.", foto.Id);
                break;
            }
        }

        if (republicadas > 0)
            log.LogInformation("{Quantidade} foto(s) recolocada(s) na fila.", republicadas);
        return republicadas;
    }
}
