using AcheiMinhaFoto.Application.Abstracoes;
using AcheiMinhaFoto.Application.Fotos;
using AcheiMinhaFoto.Application.Indexacao;
using AcheiMinhaFoto.Domain.Eventos;
using Microsoft.Extensions.Logging;

namespace AcheiMinhaFoto.Application.Eventos;

public class EventoService(
    IEventoRepository eventos,
    IFotoRepository fotos,
    IArmazenamento armazenamento,
    IUnidadeDeTrabalho unidade,
    IServicoDeIa ia,
    TimeProvider relogio,
    ILogger<EventoService> log)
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
        EventoResponse.De(await eventos.ObterDoSolicitanteAsync(id, quem, ct));

    public async Task<EventoResponse> AtualizarAsync(Guid id, EventoRequest request, Solicitante quem, CancellationToken ct)
    {
        var evento = await eventos.ObterDoSolicitanteAsync(id, quem, ct);
        evento.Atualizar(request.ParaDados());
        await unidade.SalvarAsync(ct);
        return EventoResponse.De(evento);
    }

    public async Task<EventoResponse> PublicarAsync(Guid id, Solicitante quem, CancellationToken ct)
    {
        var evento = await eventos.ObterDoSolicitanteAsync(id, quem, ct);
        evento.Publicar();
        await unidade.SalvarAsync(ct);
        return EventoResponse.De(evento);
    }

    public async Task<EventoResponse> EncerrarAsync(Guid id, Solicitante quem, CancellationToken ct)
    {
        var evento = await eventos.ObterDoSolicitanteAsync(id, quem, ct);
        evento.Encerrar();
        await unidade.SalvarAsync(ct);
        return EventoResponse.De(evento);
    }

    public async Task ExcluirAsync(Guid id, Solicitante quem, CancellationToken ct)
    {
        var evento = await eventos.ObterDoSolicitanteAsync(id, quem, ct);
        evento.GarantirQuePodeSerExcluido();
        // o evento sai do banco por último: se os rostos ou os arquivos falharem, o fotógrafo repete a exclusão
        await ia.ExcluirEventoAsync(evento.Id, ct);
        // o banco apaga as fotos em cascata, então as chaves são lidas antes
        foreach (var foto in await fotos.ListarTodasAsync(evento.Id, ct))
            await armazenamento.ExcluirArquivosAsync(foto, ct);
        eventos.Remover(evento);
        await unidade.SalvarAsync(ct);

        try
        {
            // segunda passada, contra uma indexação simultânea
            await ia.ExcluirEventoAsync(evento.Id, ct);
        }
        catch (Exception erro) when (erro is not OperationCanceledException)
        {
            log.LogWarning(erro, "Não foi possível repetir a exclusão dos rostos do evento {EventoId}.", evento.Id);
        }
    }
}
