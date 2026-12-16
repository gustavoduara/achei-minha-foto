using AcheiMinhaFoto.Application.Pedidos;
using AcheiMinhaFoto.Application.Comum;
using AcheiMinhaFoto.Application.Pagamentos;
using AcheiMinhaFoto.Domain.Comum;
using AcheiMinhaFoto.Domain.Eventos;
using AcheiMinhaFoto.Domain.Pedidos;

namespace AcheiMinhaFoto.UnitTests.Application;

public class PedidoServiceTests
{
    private static readonly CancellationToken Ct = CancellationToken.None;

    [Fact]
    public async Task Cria_o_pedido_com_preco_do_evento_e_devolve_o_token_uma_vez()
    {
        var f = new PedidoFixture();
        var fotos = new[] { f.Lgpd.FotoIndexada(), f.Lgpd.FotoIndexada() };

        var criado = await f.ComprarAsync(fotos);

        Assert.Equal(20m, criado.Pedido.Total);
        Assert.Equal(StatusPedido.AguardandoPagamento, criado.Pedido.Status);
        Assert.StartsWith("PIX-", criado.Pedido.PixCopiaECola);
        Assert.Equal(2, criado.Pedido.Itens.Count);
        Assert.All(criado.Pedido.Itens, i => Assert.Null(i.UrlDownload));
        // o banco só guarda o hash: o token em si não aparece no pedido salvo
        var salvo = Assert.Single(f.Pedidos.Todos);
        Assert.DoesNotContain(criado.Token.Split('.')[1], salvo.SegredoHash);
        Assert.Equal("falso", salvo.Provedor);
        Assert.Equal(20m, Assert.Single(f.Gateway.Criadas).Valor);
    }

    [Fact]
    public async Task Sem_consentimento_nao_compra()
    {
        var f = new PedidoFixture();
        var foto = f.Lgpd.FotoIndexada();

        foreach (var comprovante in new string?[] { null, "", "lixo" })
            await Assert.ThrowsAsync<AcessoNegadoException>(() => f.ComprarAsync(comprovante!, foto));

        Assert.Empty(f.Pedidos.Todos);
        Assert.Empty(f.Gateway.Criadas);
    }

    [Fact]
    public async Task Foto_de_outro_evento_ou_inexistente_derruba_o_pedido_inteiro()
    {
        var f = new PedidoFixture();
        var minha = f.Lgpd.FotoIndexada();
        var outroEvento = Evento.Criar(Guid.NewGuid(), new DadosEvento("Outro", new DateOnly(2026, 12, 1), 5m), f.Lgpd.Relogio.Agora);
        outroEvento.Publicar();
        f.Lgpd.Eventos.Adicionar(outroEvento);
        var alheia = f.Lgpd.FotoIndexada(outroEvento);

        await Assert.ThrowsAsync<RegraDeNegocioException>(() => f.ComprarAsync(minha, alheia));
        Assert.Empty(f.Pedidos.Todos);
    }

    [Fact]
    public async Task Evento_que_nao_aceita_busca_responde_como_inexistente()
    {
        var f = new PedidoFixture();
        var foto = f.Lgpd.FotoIndexada();
        var comprovante = await f.ComprovanteAsync();
        f.Lgpd.Evento.Encerrar();

        await Assert.ThrowsAsync<NaoEncontradoException>(() => f.ComprarAsync(comprovante, foto));
    }

    [Fact]
    public async Task Falha_do_provedor_cancela_o_pedido_e_avisa_que_esta_indisponivel()
    {
        var f = new PedidoFixture { };
        f.Gateway.FalharAoCriar = true;

        await Assert.ThrowsAsync<ServicoIndisponivelException>(() => f.ComprarAsync(f.Lgpd.FotoIndexada()));

        Assert.Equal(StatusPedido.Cancelado, Assert.Single(f.Pedidos.Todos).Status);
    }

    [Fact]
    public async Task Pedido_so_abre_com_o_token_certo_e_todas_as_falhas_respondem_igual()
    {
        var f = new PedidoFixture();
        var criado = await f.ComprarAsync(f.Lgpd.FotoIndexada());
        var outro = await f.ComprarAsync(f.Lgpd.FotoIndexada());
        var id = criado.Pedido.Id;

        Assert.Equal(id, (await f.Servico.ObterAsync(id, criado.Token, Ct)).Id);

        var invalidos = new string?[]
        {
            null,
            "",
            "lixo",
            outro.Token,
            $"{id:N}.{new string('A', 43)}",
            criado.Token + "x",
        };
        foreach (var token in invalidos)
        {
            var erro = await Assert.ThrowsAsync<AcessoNegadoException>(() => f.Servico.ObterAsync(id, token, Ct));
            Assert.Equal(PedidoService.MensagemDeNegacao, erro.Message);
        }

        var inexistente = await Assert.ThrowsAsync<AcessoNegadoException>(
            () => f.Servico.ObterAsync(Guid.NewGuid(), criado.Token, Ct));
        Assert.Equal(PedidoService.MensagemDeNegacao, inexistente.Message);
    }

    [Fact]
    public async Task Links_de_download_so_existem_depois_de_pago()
    {
        var f = new PedidoFixture();
        var criado = await f.ComprarAsync(f.Lgpd.FotoIndexada());
        Assert.All((await f.Servico.ObterAsync(criado.Pedido.Id, criado.Token, Ct)).Itens, i => Assert.Null(i.UrlDownload));

        var pago = await f.Servico.SimularPagamentoAsync(criado.Pedido.Id, criado.Token, Ct);

        Assert.Equal(StatusPedido.Pago, pago.Status);
        Assert.Null(pago.PixCopiaECola);
        Assert.All(pago.Itens, i => Assert.Contains("Originais", i.UrlDownload));
        Assert.Equal(f.Lgpd.Relogio.Agora + PedidoService.ValidadeDoDownload, pago.ValidadeDosLinks);
    }

    [Fact]
    public async Task Simular_exige_o_token_e_um_provedor_simulado()
    {
        var f = new PedidoFixture();
        var criado = await f.ComprarAsync(f.Lgpd.FotoIndexada());

        await Assert.ThrowsAsync<AcessoNegadoException>(() => f.Servico.SimularPagamentoAsync(criado.Pedido.Id, "lixo", Ct));

        f.Gateway.Disponivel = false;
        await Assert.ThrowsAsync<NaoEncontradoException>(() => f.Servico.SimularPagamentoAsync(criado.Pedido.Id, criado.Token, Ct));
        Assert.Equal(StatusPedido.AguardandoPagamento, f.Pedidos.Todos[0].Status);
        Assert.False((await f.Servico.ObterAsync(criado.Pedido.Id, criado.Token, Ct)).Simulado);
    }

    [Fact]
    public async Task Conferir_pergunta_ao_provedor_quando_o_webhook_nao_chegou()
    {
        var f = new PedidoFixture();
        var criado = await f.ComprarAsync(f.Lgpd.FotoIndexada());
        f.Gateway.Cobrancas["cob_1"] = new SituacaoDaCobranca(EstadoDaCobranca.Aprovada, 10m);

        var resposta = await f.Servico.ConferirAsync(criado.Pedido.Id, criado.Token, Ct);

        Assert.Equal(StatusPedido.Pago, resposta.Status);
    }

    [Fact]
    public async Task Pedido_vencido_sem_pagamento_e_cancelado_ao_ser_consultado()
    {
        var f = new PedidoFixture();
        var criado = await f.ComprarAsync(f.Lgpd.FotoIndexada());

        // dentro da folga o pedido ainda aguarda: o provedor pode estar fechando a conta
        f.Lgpd.Relogio.Agora += PedidoService.ValidadeDaCobranca;
        Assert.Equal(StatusPedido.AguardandoPagamento, (await f.Servico.ObterAsync(criado.Pedido.Id, criado.Token, Ct)).Status);

        f.Lgpd.Relogio.Agora += ConfirmacaoDePagamentoService.FolgaParaCancelar;
        Assert.Equal(StatusPedido.Cancelado, (await f.Servico.ObterAsync(criado.Pedido.Id, criado.Token, Ct)).Status);
    }

    [Fact]
    public async Task Pedido_vencido_mas_pago_no_provedor_e_liberado()
    {
        var f = new PedidoFixture();
        var criado = await f.ComprarAsync(f.Lgpd.FotoIndexada());
        f.Gateway.Cobrancas["cob_1"] = new SituacaoDaCobranca(EstadoDaCobranca.Aprovada, 10m);
        f.Lgpd.Relogio.Agora += PedidoService.ValidadeDaCobranca + ConfirmacaoDePagamentoService.FolgaParaCancelar;

        Assert.Equal(StatusPedido.Pago, (await f.Servico.ObterAsync(criado.Pedido.Id, criado.Token, Ct)).Status);
    }
}
