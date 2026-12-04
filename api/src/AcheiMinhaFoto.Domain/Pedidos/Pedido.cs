using AcheiMinhaFoto.Domain.Comum;
using AcheiMinhaFoto.Domain.Eventos;
using AcheiMinhaFoto.Domain.Fotos;
using AcheiMinhaFoto.Domain.Usuarios;

namespace AcheiMinhaFoto.Domain.Pedidos;

public class Pedido : Entidade
{
    private readonly List<ItemPedido> _itens = [];

    public Guid EventoId { get; private set; }
    public string EmailComprador { get; private set; } = null!;
    public decimal Total { get; private set; }
    public StatusPedido Status { get; private set; }
    public DateTimeOffset? PagoEm { get; private set; }
    public IReadOnlyCollection<ItemPedido> Itens => _itens;

    private Pedido() { }

    /// <summary>O preço vem sempre do evento, nunca do cliente.</summary>
    public static Pedido Criar(Evento evento, IReadOnlyCollection<Foto> fotos, string emailComprador, DateTimeOffset agora)
    {
        if (evento.Status != StatusEvento.Publicado)
            throw new RegraDeNegocioException("O evento não está aberto para compras.");
        if (fotos.Count == 0)
            throw new RegraDeNegocioException("Escolha pelo menos uma foto.");
        if (fotos.Any(foto => foto.EventoId != evento.Id))
            throw new RegraDeNegocioException("Há fotos de outro evento no pedido.");

        var pedido = new Pedido
        {
            EventoId = evento.Id,
            EmailComprador = Usuario.NormalizarEmail(Garantir.Texto(emailComprador, "E-mail", Usuario.TamanhoMaximoEmail)),
            Status = StatusPedido.AguardandoPagamento,
            CriadoEm = agora,
        };
        pedido._itens.AddRange(fotos.DistinctBy(foto => foto.Id)
            .Select(foto => ItemPedido.Criar(pedido.Id, foto.Id, evento.PrecoPorFoto, agora)));
        pedido.Total = pedido._itens.Sum(item => item.Preco);
        return pedido;
    }

    /// <summary>Repetir a confirmação não tem efeito, porque o webhook pode chegar duas vezes.</summary>
    public void ConfirmarPagamento(DateTimeOffset agora)
    {
        if (Status == StatusPedido.Pago)
            return;
        if (Status == StatusPedido.Cancelado)
            throw new RegraDeNegocioException("O pedido foi cancelado.");
        Status = StatusPedido.Pago;
        PagoEm = agora;
    }

    public void Cancelar()
    {
        if (Status == StatusPedido.Pago)
            throw new RegraDeNegocioException("Um pedido pago não pode ser cancelado.");
        Status = StatusPedido.Cancelado;
    }
}
