using System.Security.Cryptography;
using System.Text;
using AcheiMinhaFoto.Domain.Comum;
using AcheiMinhaFoto.Domain.Eventos;
using AcheiMinhaFoto.Domain.Fotos;
using AcheiMinhaFoto.Domain.Usuarios;

namespace AcheiMinhaFoto.Domain.Pedidos;

public class Pedido : Entidade
{
    public const int MaximoDeFotos = 100;
    public const int TamanhoDoHash = 64;

    private readonly List<ItemPedido> _itens = [];

    public Guid EventoId { get; private set; }
    public string EmailComprador { get; private set; } = null!;
    public decimal Total { get; private set; }
    public StatusPedido Status { get; private set; }
    public DateTimeOffset? PagoEm { get; private set; }

    /// <summary>Hash do segredo do link do pedido: quem lê o banco não consegue abrir o pedido de ninguém.</summary>
    public string SegredoHash { get; private set; } = null!;

    /// <summary>Até quando a cobrança Pix vale.</summary>
    public DateTimeOffset ExpiraEm { get; private set; }

    public string? Provedor { get; private set; }
    public string? CobrancaId { get; private set; }
    public string? PixCopiaECola { get; private set; }
    public IReadOnlyCollection<ItemPedido> Itens => _itens;

    private Pedido() { }

    /// <summary>O preço vem sempre do evento, nunca do cliente.</summary>
    public static Pedido Criar(
        Evento evento, IReadOnlyCollection<Foto> fotos, string emailComprador, string segredoHash, TimeSpan validade, DateTimeOffset agora)
    {
        if (evento.Status != StatusEvento.Publicado)
            throw new RegraDeNegocioException("O evento não está aberto para compras.");
        if (fotos.Count == 0)
            throw new RegraDeNegocioException("Escolha pelo menos uma foto.");
        if (fotos.Any(foto => foto.EventoId != evento.Id))
            throw new RegraDeNegocioException("Há fotos de outro evento no pedido.");
        if (fotos.Any(foto => foto.Status != StatusFoto.Indexada))
            throw new RegraDeNegocioException("Há fotos que ainda não estão disponíveis para compra.");

        var unicas = fotos.DistinctBy(foto => foto.Id).ToArray();
        if (unicas.Length > MaximoDeFotos)
            throw new RegraDeNegocioException($"Um pedido aceita no máximo {MaximoDeFotos} fotos.");
        if (segredoHash is not { Length: TamanhoDoHash } || !segredoHash.All(char.IsAsciiHexDigitLower))
            throw new RegraDeNegocioException("O segredo do pedido é inválido.");

        var pedido = new Pedido
        {
            EventoId = evento.Id,
            EmailComprador = Usuario.NormalizarEmail(Garantir.Texto(emailComprador, "E-mail", Usuario.TamanhoMaximoEmail)),
            Status = StatusPedido.AguardandoPagamento,
            SegredoHash = segredoHash,
            ExpiraEm = agora + validade,
            CriadoEm = agora,
        };
        pedido._itens.AddRange(unicas.Select(foto => ItemPedido.Criar(pedido.Id, foto.Id, evento.PrecoPorFoto, agora)));
        pedido.Total = pedido._itens.Sum(item => item.Preco);
        return pedido;
    }

    /// <summary>Guarda a cobrança criada no provedor, para o webhook achar o pedido e o Pix poder ser mostrado de novo.</summary>
    public void RegistrarCobranca(string provedor, string cobrancaId, string pixCopiaECola)
    {
        if (CobrancaId is not null)
            throw new RegraDeNegocioException("O pedido já tem uma cobrança.");
        Provedor = Garantir.Texto(provedor, "Provedor", 30);
        CobrancaId = Garantir.Texto(cobrancaId, "Cobrança", 100);
        PixCopiaECola = Garantir.Texto(pixCopiaECola, "Pix", 1000);
    }

    /// <summary>Compara em tempo constante, para o tempo de resposta não revelar o quanto o segredo acertou.</summary>
    public bool ConfereCom(string segredoHash) =>
        CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(SegredoHash), Encoding.ASCII.GetBytes(segredoHash ?? ""));

    public bool Expirou(DateTimeOffset agora) => Status == StatusPedido.AguardandoPagamento && agora >= ExpiraEm;

    /// <summary>
    /// Repetir a confirmação não tem efeito, porque o webhook pode chegar duas vezes.
    /// </summary>
    /// <returns>Verdadeiro só quando o pedido passou a pago agora.</returns>
    public bool ConfirmarPagamento(DateTimeOffset agora)
    {
        if (Status == StatusPedido.Pago)
            return false;
        if (Status == StatusPedido.Cancelado)
            throw new RegraDeNegocioException("O pedido foi cancelado.");
        Status = StatusPedido.Pago;
        PagoEm = agora;
        return true;
    }

    public void Cancelar()
    {
        if (Status == StatusPedido.Pago)
            throw new RegraDeNegocioException("Um pedido pago não pode ser cancelado.");
        Status = StatusPedido.Cancelado;
    }
}
