using AcheiMinhaFoto.Api.Autenticacao;
using AcheiMinhaFoto.Application.Comum;
using AcheiMinhaFoto.Application.Eventos;
using AcheiMinhaFoto.Application.Indexacao;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace AcheiMinhaFoto.Api.Progresso;

/// <summary>
/// Progresso da indexação em tempo real. Só entra no grupo de um evento quem pode gerenciá-lo;
/// o servidor envia <c>ProgressoAtualizado</c> com a foto e o resumo do evento.
/// </summary>
[Authorize(Policy = Politicas.GerenciarEventos)]
public class ProgressoHub(EventoService eventos) : Hub
{
    public const string Rota = "/hubs/progresso";
    public const string EventoDoCliente = "ProgressoAtualizado";

    public static string Grupo(Guid eventoId) => $"evento-{eventoId:N}";

    public async Task EntrarNoEvento(Guid eventoId)
    {
        var quem = new Solicitante(Context.User!.ObterId(), Context.User!.EhAdmin());
        try
        {
            // a mesma regra da API: fotógrafo só enxerga os próprios eventos; admin enxerga todos
            await eventos.ObterAsync(eventoId, quem, Context.ConnectionAborted);
        }
        catch (NaoEncontradoException)
        {
            // HubException é a única exceção cuja mensagem chega ao cliente
            throw new HubException("Evento não encontrado.");
        }

        await Groups.AddToGroupAsync(Context.ConnectionId, Grupo(eventoId), Context.ConnectionAborted);
    }

    public Task SairDoEvento(Guid eventoId) =>
        Groups.RemoveFromGroupAsync(Context.ConnectionId, Grupo(eventoId), Context.ConnectionAborted);
}

public sealed class NotificadorSignalR(IHubContext<ProgressoHub> hub) : INotificadorDeProgresso
{
    public Task NotificarAsync(ProgressoDoEvento progresso, CancellationToken ct) =>
        hub.Clients.Group(ProgressoHub.Grupo(progresso.Foto.EventoId))
            .SendAsync(ProgressoHub.EventoDoCliente, progresso, ct);
}
