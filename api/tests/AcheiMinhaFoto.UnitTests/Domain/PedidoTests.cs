using AcheiMinhaFoto.Domain.Comum;
using AcheiMinhaFoto.Domain.Eventos;
using AcheiMinhaFoto.Domain.Fotos;
using AcheiMinhaFoto.Domain.Pedidos;

namespace AcheiMinhaFoto.UnitTests.Domain;

public class PedidoTests
{
    private static readonly DateTimeOffset Agora = new(2026, 12, 4, 12, 0, 0, TimeSpan.Zero);

    private static Evento EventoPublicado()
    {
        var evento = Evento.Criar(Guid.NewGuid(), new DadosEvento("Show", new DateOnly(2026, 12, 1), 10m), Agora);
        evento.Publicar();
        return evento;
    }

    private static Foto FotoDe(Guid eventoId) => Foto.Criar(eventoId, "a.jpg", "chave", "image/jpeg", 10, Agora);

    [Fact]
    public void Soma_o_preco_do_evento_sem_repetir_fotos()
    {
        var evento = EventoPublicado();
        var foto = FotoDe(evento.Id);

        var pedido = Pedido.Criar(evento, [foto, foto, FotoDe(evento.Id)], "Ana@Exemplo.com", Agora);

        Assert.Equal(2, pedido.Itens.Count);
        Assert.Equal(20m, pedido.Total);
        Assert.Equal("ana@exemplo.com", pedido.EmailComprador);
    }

    [Fact]
    public void Recusa_foto_de_outro_evento()
    {
        var evento = EventoPublicado();

        Assert.Throws<RegraDeNegocioException>(() => Pedido.Criar(evento, [FotoDe(Guid.NewGuid())], "a@b.com", Agora));
    }

    [Fact]
    public void Recusa_pedido_vazio_ou_de_evento_nao_publicado()
    {
        var rascunho = Evento.Criar(Guid.NewGuid(), new DadosEvento("Show", new DateOnly(2026, 12, 1), 10m), Agora);

        Assert.Throws<RegraDeNegocioException>(() => Pedido.Criar(EventoPublicado(), [], "a@b.com", Agora));
        Assert.Throws<RegraDeNegocioException>(() => Pedido.Criar(rascunho, [FotoDe(rascunho.Id)], "a@b.com", Agora));
    }

    [Fact]
    public void Confirmar_duas_vezes_mantem_a_primeira_data()
    {
        var evento = EventoPublicado();
        var pedido = Pedido.Criar(evento, [FotoDe(evento.Id)], "a@b.com", Agora);

        pedido.ConfirmarPagamento(Agora.AddMinutes(1));
        pedido.ConfirmarPagamento(Agora.AddMinutes(9));

        Assert.Equal(StatusPedido.Pago, pedido.Status);
        Assert.Equal(Agora.AddMinutes(1), pedido.PagoEm);
        Assert.Throws<RegraDeNegocioException>(pedido.Cancelar);
    }
}
