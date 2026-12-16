using AcheiMinhaFoto.Application.Abstracoes;
using AcheiMinhaFoto.Application.Comum;
using AcheiMinhaFoto.Application.Eventos;
using AcheiMinhaFoto.Domain.Fotos;
using Microsoft.Extensions.Logging;

namespace AcheiMinhaFoto.Application.Indexacao;

public record ReprocessamentoResponse(int Reenfileiradas);

/// <summary>Consulta e controle do processamento das fotos de um evento, para o fotógrafo.</summary>
public class ProcessamentoDeFotosService(
    IEventoRepository eventos,
    IFotoRepository fotos,
    IUnidadeDeTrabalho unidade,
    IFilaDeIndexacao fila,
    TimeProvider relogio,
    ILogger<ProcessamentoDeFotosService> log)
{
    /// <summary>Estado inicial do painel; depois dele, o SignalR traz as mudanças.</summary>
    public async Task<ResumoDoEvento> ObterResumoAsync(Guid eventoId, Solicitante quem, CancellationToken ct)
    {
        await eventos.ObterDoSolicitanteAsync(eventoId, quem, ct);
        var contagem = await fotos.ContarPorStatusAsync(eventoId, ct);
        return Progresso.Resumir(eventoId, contagem);
    }

    public async Task<ReprocessamentoResponse> ReprocessarFotoAsync(
        Guid eventoId, Guid fotoId, Solicitante quem, CancellationToken ct)
    {
        var evento = await eventos.ObterDoSolicitanteAsync(eventoId, quem, ct);
        evento.GarantirQueAindaGuardaBiometria();
        var foto = await fotos.ObterAsync(eventoId, fotoId, ct)
            ?? throw new NaoEncontradoException("Foto não encontrada.");

        foto.Reenfileirar(relogio.GetUtcNow());
        await unidade.SalvarAsync(ct);
        await PublicarAsync(foto, ct);
        return new ReprocessamentoResponse(1);
    }

    public async Task<ReprocessamentoResponse> ReprocessarFalhasAsync(Guid eventoId, Solicitante quem, CancellationToken ct)
    {
        var evento = await eventos.ObterDoSolicitanteAsync(eventoId, quem, ct);
        evento.GarantirQueAindaGuardaBiometria();
        var falhas = await fotos.ListarPorStatusAsync(eventoId, StatusFoto.Falhou, ct);
        if (falhas.Count == 0)
            return new ReprocessamentoResponse(0);

        var agora = relogio.GetUtcNow();
        foreach (var foto in falhas)
            foto.Reenfileirar(agora);
        await unidade.SalvarAsync(ct);

        foreach (var foto in falhas)
            await PublicarAsync(foto, ct);
        return new ReprocessamentoResponse(falhas.Count);
    }

    private async Task PublicarAsync(Foto foto, CancellationToken ct)
    {
        try
        {
            await fila.PublicarAsync(new MensagemDeIndexacao(foto.Id, foto.EventoId), ct);
        }
        catch (Exception erro) when (erro is not OperationCanceledException)
        {
            // a foto já voltou para pendente: a varredura de recuperação a enfileira
            log.LogWarning(erro, "Foto {FotoId} reenfileirada, mas a publicação falhou; a varredura vai recuperá-la.", foto.Id);
        }
    }
}
