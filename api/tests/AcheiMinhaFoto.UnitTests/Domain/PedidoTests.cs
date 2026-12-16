using AcheiMinhaFoto.Domain.Comum;
using AcheiMinhaFoto.Domain.Eventos;
using AcheiMinhaFoto.Domain.Fotos;
using AcheiMinhaFoto.Domain.Pedidos;

namespace AcheiMinhaFoto.UnitTests.Domain;

public class PedidoTests
{
    private static readonly DateTimeOffset Agora = new(2026, 12, 4, 12, 0, 0, TimeSpan.Zero);
    private static readonly TimeSpan Validade = TimeSpan.FromMinutes(30);
    private static readonly string Hash = new('a', 64);

    private static Evento EventoPublicado()
    {
        var evento = Evento.Criar(Guid.NewGuid(), new DadosEvento("Show", new DateOnly(2026, 12, 1), 10m), Agora);
        evento.Publicar();
        return evento;
    }

    private static Foto FotoDe(Guid eventoId, bool indexada = true)
    {
        var foto = Foto.Criar(eventoId, "a.jpg", "jpg", "image/jpeg", 10, Agora);
        if (indexada)
        {
            foto.IniciarProcessamento(Agora);
            foto.ConcluirIndexacao(1, Agora);
        }

        return foto;
    }

    private static Pedido Novo(Evento evento, params Foto[] fotos) => Pedido.Criar(evento, fotos, "a@b.com", Hash, Validade, Agora);

    [Fact]
    public void Soma_o_preco_do_evento_sem_repetir_fotos()
    {
        var evento = EventoPublicado();
        var foto = FotoDe(evento.Id);

        var pedido = Pedido.Criar(evento, [foto, foto, FotoDe(evento.Id)], "Ana@Exemplo.com", Hash, Validade, Agora);

        Assert.Equal(2, pedido.Itens.Count);
        Assert.Equal(20m, pedido.Total);
        Assert.Equal("ana@exemplo.com", pedido.EmailComprador);
        Assert.Equal(Agora + Validade, pedido.ExpiraEm);
        Assert.Equal(StatusPedido.AguardandoPagamento, pedido.Status);
    }

    [Fact]
    public void Guarda_o_preco_do_momento_mesmo_se_o_evento_mudar_depois()
    {
        var evento = EventoPublicado();
        var pedido = Novo(evento, FotoDe(evento.Id));

        evento.Atualizar(new DadosEvento("Show", new DateOnly(2026, 12, 1), 99m));

        Assert.Equal(10m, pedido.Total);
        Assert.All(pedido.Itens, item => Assert.Equal(10m, item.Preco));
    }

    [Fact]
    public void Recusa_foto_de_outro_evento()
    {
        var evento = EventoPublicado();

        Assert.Throws<RegraDeNegocioException>(() => Novo(evento, FotoDe(Guid.NewGuid())));
    }

    [Fact]
    public void Recusa_foto_que_ainda_nao_foi_indexada()
    {
        var evento = EventoPublicado();

        Assert.Throws<RegraDeNegocioException>(() => Novo(evento, FotoDe(evento.Id, indexada: false)));
    }

    [Fact]
    public void Recusa_pedido_vazio_ou_de_evento_nao_publicado()
    {
        var rascunho = Evento.Criar(Guid.NewGuid(), new DadosEvento("Show", new DateOnly(2026, 12, 1), 10m), Agora);

        Assert.Throws<RegraDeNegocioException>(() => Novo(EventoPublicado()));
        Assert.Throws<RegraDeNegocioException>(() => Novo(rascunho, FotoDe(rascunho.Id)));
    }

    [Fact]
    public void Recusa_mais_fotos_do_que_o_limite()
    {
        var evento = EventoPublicado();
        var fotos = Enumerable.Range(0, Pedido.MaximoDeFotos + 1).Select(_ => FotoDe(evento.Id)).ToArray();

        Assert.Throws<RegraDeNegocioException>(() => Novo(evento, fotos));
    }

    [Theory]
    [InlineData("")]
    [InlineData("abc")]
    [InlineData("ZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZ")]
    public void Recusa_segredo_que_nao_e_um_hash(string segredo)
    {
        var evento = EventoPublicado();

        Assert.Throws<RegraDeNegocioException>(() =>
            Pedido.Criar(evento, [FotoDe(evento.Id)], "a@b.com", segredo, Validade, Agora));
    }

    [Fact]
    public void Confirmar_informa_se_mudou_e_mantem_a_primeira_data()
    {
        var evento = EventoPublicado();
        var pedido = Novo(evento, FotoDe(evento.Id));

        var primeira = pedido.ConfirmarPagamento(Agora.AddMinutes(1));
        var segunda = pedido.ConfirmarPagamento(Agora.AddMinutes(9));

        Assert.True(primeira);
        Assert.False(segunda);
        Assert.Equal(StatusPedido.Pago, pedido.Status);
        Assert.Equal(Agora.AddMinutes(1), pedido.PagoEm);
        Assert.Throws<RegraDeNegocioException>(pedido.Cancelar);
    }

    [Fact]
    public void Pedido_cancelado_nao_pode_ser_confirmado()
    {
        var evento = EventoPublicado();
        var pedido = Novo(evento, FotoDe(evento.Id));

        pedido.Cancelar();

        Assert.Throws<RegraDeNegocioException>(() => pedido.ConfirmarPagamento(Agora));
    }

    [Fact]
    public void So_expira_enquanto_aguarda_pagamento()
    {
        var evento = EventoPublicado();
        var aberto = Novo(evento, FotoDe(evento.Id));
        var pago = Novo(evento, FotoDe(evento.Id));
        pago.ConfirmarPagamento(Agora);

        Assert.False(aberto.Expirou(Agora + Validade - TimeSpan.FromSeconds(1)));
        Assert.True(aberto.Expirou(Agora + Validade));
        Assert.False(pago.Expirou(Agora + Validade));
    }

    [Fact]
    public void Confere_o_segredo_pelo_hash_e_recusa_outro()
    {
        var evento = EventoPublicado();
        var pedido = Novo(evento, FotoDe(evento.Id));

        Assert.True(pedido.ConfereCom(Hash));
        Assert.False(pedido.ConfereCom(new string('b', 64)));
        Assert.False(pedido.ConfereCom(""));
    }

    [Fact]
    public void Registra_a_cobranca_uma_unica_vez()
    {
        var evento = EventoPublicado();
        var pedido = Novo(evento, FotoDe(evento.Id));

        pedido.RegistrarCobranca("simulado", "sim_1", "000201...");

        Assert.Equal("sim_1", pedido.CobrancaId);
        Assert.Throws<RegraDeNegocioException>(() => pedido.RegistrarCobranca("simulado", "sim_2", "000201..."));
    }
}
