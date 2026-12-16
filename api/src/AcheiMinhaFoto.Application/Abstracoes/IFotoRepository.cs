using AcheiMinhaFoto.Domain.Fotos;

namespace AcheiMinhaFoto.Application.Abstracoes;

public interface IFotoRepository
{
    /// <summary>Só encontra a foto se ela for do evento informado.</summary>
    Task<Foto?> ObterAsync(Guid eventoId, Guid fotoId, CancellationToken ct);

    /// <summary>Busca sem filtrar por evento; o consumidor da fila só conhece o id da foto.</summary>
    Task<Foto?> ObterPorIdAsync(Guid fotoId, CancellationToken ct);

    /// <summary>Só fotos indexadas do evento: ids de outro evento são ignorados, por mais que a IA os devolva.</summary>
    Task<IReadOnlyList<Foto>> ListarIndexadasPorIdsAsync(Guid eventoId, IReadOnlyCollection<Guid> ids, CancellationToken ct);

    /// <summary>Busca por ids sem filtrar por evento; o pedido já pertence a um evento e a ele se limita.</summary>
    Task<IReadOnlyList<Foto>> ListarPorIdsAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct);

    /// <summary>Fotos de um evento em determinado estado, já rastreadas para alteração.</summary>
    Task<IReadOnlyList<Foto>> ListarPorStatusAsync(Guid eventoId, StatusFoto status, CancellationToken ct);

    /// <summary>Fotos pendentes ou em processamento que pararam, já rastreadas para alteração.</summary>
    Task<IReadOnlyList<Foto>> ListarParaRecuperacaoAsync(
        DateTimeOffset pendentesAntesDe, DateTimeOffset processandoAntesDe, int limite, CancellationToken ct);

    Task<IReadOnlyDictionary<StatusFoto, int>> ContarPorStatusAsync(Guid eventoId, CancellationToken ct);

    Task<Pagina<Foto>> ListarAsync(Guid eventoId, int numero, int tamanho, CancellationToken ct);
    Task<IReadOnlyList<Foto>> ListarTodasAsync(Guid eventoId, CancellationToken ct);
    /// <summary>A foto foi vendida ou tem um Pix em aberto.</summary>
    Task<bool> EstaEmPedidoAsync(Guid fotoId, CancellationToken ct);

    /// <summary>Apaga os pedidos cancelados que citam a foto; eles não valem nada e a impediriam de sair.</summary>
    Task RemoverPedidosCanceladosAsync(Guid fotoId, CancellationToken ct);
    /// <summary>
    /// Consulta o banco na hora, sem usar o que já está em memória: a foto ainda existe e o evento dela ainda
    /// guarda biometria.
    /// </summary>
    Task<bool> PodeTerRostosAsync(Guid fotoId, CancellationToken ct);

    void Adicionar(Foto foto);
    void Remover(Foto foto);
}
