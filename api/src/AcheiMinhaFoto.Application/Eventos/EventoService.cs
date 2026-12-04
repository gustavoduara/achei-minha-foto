using AcheiMinhaFoto.Application.Abstracoes;
using AcheiMinhaFoto.Application.Comum;
using AcheiMinhaFoto.Domain.Eventos;

namespace AcheiMinhaFoto.Application.Eventos;

public class EventoService(IEventoRepository eventos, IUnidadeDeTrabalho unidade, TimeProvider relogio)
{
    public const int TamanhoMaximoDaPagina = 100;

    public async Task<EventoResponse> CriarAsync(EventoRequest request, Solicitante quem, CancellationToken ct)
    {
        var evento = Evento.Criar(quem.UsuarioId, request.ParaDados(), relogio.GetUtcNow());
        eventos.Adicionar(evento);
        await unidade.SalvarAsync(ct);
        return EventoResponse.De(evento);
    }

    public async Task<Pagina<EventoResponse>> ListarAsync(int pagina, int tamanho, Solicitante quem, CancellationToken ct)
    {
        var resultado = await eventos.ListarAsync(
            quem.EhAdmin ? null : quem.UsuarioId,
            Math.Clamp(pagina, 1, 10_000),
            Math.Clamp(tamanho, 1, TamanhoMaximoDaPagina),
            ct);

        return new Pagina<EventoResponse>(
            [.. resultado.Itens.Select(EventoResponse.De)], resultado.Numero, resultado.Tamanho, resultado.Total);
    }

    public async Task<EventoResponse> ObterAsync(Guid id, Solicitante quem, CancellationToken ct) =>
        EventoResponse.De(await BuscarDoSolicitanteAsync(id, quem, ct));

    public async Task<EventoResponse> AtualizarAsync(Guid id, EventoRequest request, Solicitante quem, CancellationToken ct)
    {
        var evento = await BuscarDoSolicitanteAsync(id, quem, ct);
        evento.Atualizar(request.ParaDados());
        await unidade.SalvarAsync(ct);
        return EventoResponse.De(evento);
    }

    public async Task<EventoResponse> PublicarAsync(Guid id, Solicitante quem, CancellationToken ct)
    {
        var evento = await BuscarDoSolicitanteAsync(id, quem, ct);
        evento.Publicar();
        await unidade.SalvarAsync(ct);
        return EventoResponse.De(evento);
    }

    public async Task<EventoResponse> EncerrarAsync(Guid id, Solicitante quem, CancellationToken ct)
    {
        var evento = await BuscarDoSolicitanteAsync(id, quem, ct);
        evento.Encerrar();
        await unidade.SalvarAsync(ct);
        return EventoResponse.De(evento);
    }

    public async Task ExcluirAsync(Guid id, Solicitante quem, CancellationToken ct)
    {
        var evento = await BuscarDoSolicitanteAsync(id, quem, ct);
        evento.GarantirQuePodeSerExcluido();
        eventos.Remover(evento);
        await unidade.SalvarAsync(ct);
    }

    // evento de outra pessoa responde como inexistente, para não confirmar que o id é real
    private async Task<Evento> BuscarDoSolicitanteAsync(Guid id, Solicitante quem, CancellationToken ct)
    {
        var evento = await eventos.ObterPorIdAsync(id, ct);
        return evento is not null && (quem.EhAdmin || evento.FotografoId == quem.UsuarioId)
            ? evento
            : throw new NaoEncontradoException("Evento não encontrado.");
    }
}
