using AcheiMinhaFoto.Domain.Comum;

namespace AcheiMinhaFoto.Domain.Pedidos;

public class ItemPedido : Entidade
{
    public Guid PedidoId { get; private set; }
    public Guid FotoId { get; private set; }

    /// <summary>Preço no momento da compra; mudanças no evento não alteram pedidos antigos.</summary>
    public decimal Preco { get; private set; }

    private ItemPedido() { }

    internal static ItemPedido Criar(Guid pedidoId, Guid fotoId, decimal preco, DateTimeOffset agora) => new()
    {
        PedidoId = pedidoId,
        FotoId = fotoId,
        Preco = preco,
        CriadoEm = agora,
    };
}
