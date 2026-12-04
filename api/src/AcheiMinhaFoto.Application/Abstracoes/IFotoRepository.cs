using AcheiMinhaFoto.Domain.Fotos;

namespace AcheiMinhaFoto.Application.Abstracoes;

public interface IFotoRepository
{
    /// <summary>Só encontra a foto se ela for do evento informado.</summary>
    Task<Foto?> ObterAsync(Guid eventoId, Guid fotoId, CancellationToken ct);

    Task<Pagina<Foto>> ListarAsync(Guid eventoId, int numero, int tamanho, CancellationToken ct);
    Task<IReadOnlyList<Foto>> ListarTodasAsync(Guid eventoId, CancellationToken ct);
    Task<bool> EstaEmPedidoAsync(Guid fotoId, CancellationToken ct);
    void Adicionar(Foto foto);
    void Remover(Foto foto);
}
