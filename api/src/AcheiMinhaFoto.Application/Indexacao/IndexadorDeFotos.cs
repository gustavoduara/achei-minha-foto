using AcheiMinhaFoto.Application.Comum;
using AcheiMinhaFoto.Application.Abstracoes;
using AcheiMinhaFoto.Domain.Fotos;
using Microsoft.Extensions.Logging;

namespace AcheiMinhaFoto.Application.Indexacao;

/// <summary>
/// Indexa uma foto no serviço de IA. É idempotente: processar duas vezes dá o mesmo resultado,
/// porque a IA substitui os rostos da foto a cada chamada.
/// </summary>
public class IndexadorDeFotos(
    IFotoRepository fotos,
    IUnidadeDeTrabalho unidade,
    IArmazenamento armazenamento,
    IServicoDeIa ia,
    INotificadorDeProgresso notificador,
    TimeProvider relogio,
    ILogger<IndexadorDeFotos> log)
{
    /// <exception cref="FalhaTemporariaException">Vale tentar de novo.</exception>
    /// <exception cref="FalhaPermanenteException">Tentar de novo não adianta.</exception>
    public async Task<ResultadoDoProcessamento> ProcessarAsync(Guid fotoId, CancellationToken ct)
    {
        var foto = await fotos.ObterPorIdAsync(fotoId, ct);
        if (foto is null)
        {
            log.LogInformation("Foto {FotoId} não existe mais; mensagem descartada.", fotoId);
            return ResultadoDoProcessamento.Ignorada;
        }

        if (foto.Status == StatusFoto.Indexada)
        {
            log.LogInformation("Foto {FotoId} já está indexada; nada a fazer.", fotoId);
            return ResultadoDoProcessamento.Ignorada;
        }

        // reprocessar devolve a foto a "pendente"; mensagem para uma foto que falhou é cópia antiga
        if (foto.Status == StatusFoto.Falhou)
            return ResultadoDoProcessamento.Ignorada;

        foto.IniciarProcessamento(relogio.GetUtcNow());
        await unidade.SalvarAsync(ct);
        await NotificarAsync(foto, ct);

        // a retenção pode ter apagado os rostos do evento enquanto a foto esperava na fila
        if (!await fotos.PodeTerRostosAsync(foto.Id, ct))
        {
            foto.RegistrarFalha("Os dados biométricos deste evento já foram apagados.", relogio.GetUtcNow());
            await unidade.SalvarAsync(ct);
            await NotificarAsync(foto, ct);
            return ResultadoDoProcessamento.Ignorada;
        }

        var original = await LerOriginalAsync(foto, ct);
        var resultado = await ia.IndexarAsync(foto.EventoId, foto.Id, original, foto.TipoConteudo, ct);

        // a foto ou a biometria do evento podem ter sido apagadas durante a chamada: os rostos não podem ficar
        if (!await fotos.PodeTerRostosAsync(foto.Id, ct))
        {
            await ia.ExcluirFotoAsync(foto.EventoId, foto.Id, ct);
            log.LogInformation("Foto {FotoId}: rostos descartados, a foto ou a biometria do evento foi apagada.", foto.Id);
            return ResultadoDoProcessamento.Ignorada;
        }

        foto.ConcluirIndexacao(resultado.RostosIndexados, relogio.GetUtcNow());
        await unidade.SalvarAsync(ct);
        await NotificarAsync(foto, ct);
        Metricas.FotoIndexada();
        log.LogInformation(
            "Foto {FotoId} indexada: {Detectados} rostos detectados, {Indexados} indexados.",
            fotoId, resultado.RostosDetectados, resultado.RostosIndexados);
        return ResultadoDoProcessamento.Concluida;
    }

    /// <summary>Chamado quando as tentativas acabaram ou o erro não tem conserto.</summary>
    public async Task RegistrarFalhaAsync(Guid fotoId, string motivo, CancellationToken ct)
    {
        var foto = await fotos.ObterPorIdAsync(fotoId, ct);
        if (foto is null || foto.Status == StatusFoto.Indexada)
            return;

        foto.RegistrarFalha(motivo, relogio.GetUtcNow());
        await unidade.SalvarAsync(ct);
        await NotificarAsync(foto, ct);
        Metricas.FotoComFalha();
        log.LogWarning("Foto {FotoId} marcada como falha: {Motivo}", fotoId, foto.MotivoDaFalha);
    }

    private async Task<byte[]> LerOriginalAsync(Foto foto, CancellationToken ct)
    {
        try
        {
            return await armazenamento.BaixarAsync(Repositorio.Originais, foto.ChaveOriginal, ct);
        }
        catch (FileNotFoundException erro)
        {
            throw new FalhaPermanenteException("O arquivo original não existe mais no armazenamento.", erro);
        }
    }

    private async Task NotificarAsync(Foto foto, CancellationToken ct)
    {
        try
        {
            var contagem = await fotos.ContarPorStatusAsync(foto.EventoId, ct);
            await notificador.NotificarAsync(Progresso.De(foto, contagem), ct);
        }
        catch (Exception erro) when (erro is not OperationCanceledException)
        {
            // o progresso em tempo real é uma conveniência: não pode derrubar a indexação
            log.LogWarning(erro, "Não foi possível notificar o progresso da foto {FotoId}.", foto.Id);
        }
    }
}
