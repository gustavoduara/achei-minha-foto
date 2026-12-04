using AcheiMinhaFoto.Application.Abstracoes;
using AcheiMinhaFoto.Application.Comum;
using AcheiMinhaFoto.Domain.Eventos;

namespace AcheiMinhaFoto.Application.Eventos;

internal static class EventoDoSolicitante
{
    /// <summary>Evento de outra pessoa responde como inexistente, para não confirmar que o id é real.</summary>
    public static async Task<Evento> ObterDoSolicitanteAsync(
        this IEventoRepository eventos, Guid id, Solicitante quem, CancellationToken ct)
    {
        var evento = await eventos.ObterPorIdAsync(id, ct);
        return evento is not null && (quem.EhAdmin || evento.FotografoId == quem.UsuarioId)
            ? evento
            : throw new NaoEncontradoException("Evento não encontrado.");
    }
}
