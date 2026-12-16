using AcheiMinhaFoto.Domain.Pedidos;

namespace AcheiMinhaFoto.Application.Abstracoes;

public record TotaisDeVendas(int Pedidos, int Fotos, decimal Receita);

public record VendasDoEvento(Guid EventoId, string EventoNome, int Pedidos, int Fotos, decimal Receita);

public record VendaListada(
    Guid PedidoId, Guid EventoId, string EventoNome, DateTimeOffset PagoEm, int Fotos, decimal Total, string EmailComprador);

public interface IPedidoRepository
{
    /// <summary>Com os itens, já rastreado para alteração.</summary>
    Task<Pedido?> ObterPorIdAsync(Guid id, CancellationToken ct);

    /// <summary>O webhook só conhece a cobrança do provedor.</summary>
    Task<Pedido?> ObterPorCobrancaAsync(string provedor, string cobrancaId, CancellationToken ct);

    void Adicionar(Pedido pedido);

    /// <summary>Pedidos ainda aguardando cujo Pix venceu antes do instante dado, rastreados para alteração.</summary>
    Task<IReadOnlyList<Pedido>> ListarAguardandoVencidosAsync(DateTimeOffset antesDe, int limite, CancellationToken ct);

    /// <summary>Só pedidos pagos. Sem fotógrafo, considera todos os eventos.</summary>
    Task<TotaisDeVendas> TotalizarAsync(Guid? fotografoId, CancellationToken ct);

    Task<IReadOnlyList<VendasDoEvento>> TotalizarPorEventoAsync(Guid? fotografoId, CancellationToken ct);

    /// <summary>Pedidos pagos, do mais recente para o mais antigo.</summary>
    Task<Pagina<VendaListada>> ListarPagosAsync(Guid? fotografoId, int numero, int tamanho, CancellationToken ct);
}
