using AcheiMinhaFoto.Domain.Eventos;

namespace AcheiMinhaFoto.Application.Abstracoes;

public interface IEventoRepository
{
    Task<Evento?> ObterPorIdAsync(Guid id, CancellationToken ct);

    /// <summary>Lista os eventos de um fotógrafo; sem fotógrafo, lista todos.</summary>
    Task<Pagina<Evento>> ListarAsync(Guid? fotografoId, int numero, int tamanho, CancellationToken ct);

    void Adicionar(Evento evento);
    void Remover(Evento evento);
}
