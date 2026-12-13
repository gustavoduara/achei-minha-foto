using AcheiMinhaFoto.Domain.Eventos;

namespace AcheiMinhaFoto.Application.Abstracoes;

public interface IEventoRepository
{
    Task<Evento?> ObterPorIdAsync(Guid id, CancellationToken ct);

    /// <summary>O código já deve vir normalizado (maiúsculas, sem espaços).</summary>
    Task<Evento?> ObterPorCodigoAsync(string codigoAcesso, CancellationToken ct);

    /// <summary>Eventos cujo prazo de retenção venceu e que ainda têm rostos guardados.</summary>
    Task<IReadOnlyList<Evento>> ListarComBiometriaVencidaAsync(DateOnly hoje, int limite, CancellationToken ct);

    /// <summary>Lista os eventos de um fotógrafo; sem fotógrafo, lista todos.</summary>
    Task<Pagina<Evento>> ListarAsync(Guid? fotografoId, int numero, int tamanho, CancellationToken ct);

    void Adicionar(Evento evento);
    void Remover(Evento evento);
}
