using AcheiMinhaFoto.Application.Pedidos;
using AcheiMinhaFoto.UnitTests.Fakes;
using AcheiMinhaFoto.Application.Comum;
using AcheiMinhaFoto.Application.Pagamentos;
using AcheiMinhaFoto.Domain.Pedidos;

namespace AcheiMinhaFoto.UnitTests.Application;

public class ConfirmacaoDePagamentoServiceTests
{
    private static readonly CancellationToken Ct = CancellationToken.None;

    private static async Task<(PedidoFixture Fixture, Pedido Pedido)> ComPedidoAsync()
    {
        var f = new PedidoFixture();
        await f.ComprarAsync(f.Lgpd.FotoIndexada());
        return (f, f.Pedidos.Todos[0]);
    }

    [Fact]
    public async Task Assinatura_invalida_e_recusada_e_nada_muda()
    {
        var (f, pedido) = await ComPedidoAsync();
        f.Gateway.AssinaturaValida = false;
        f.Gateway.PagamentoDaNotificacao = "cob_1";
        f.Gateway.Cobrancas["cob_1"] = new SituacaoDaCobranca(EstadoDaCobranca.Aprovada, pedido.Total);

        await Assert.ThrowsAsync<NaoAutorizadoException>(() => f.Confirmacao.ProcessarNotificacaoAsync(GatewayFalso.Notificacao(), Ct));

        Assert.Equal(StatusPedido.AguardandoPagamento, pedido.Status);
        Assert.Equal(0, f.Gateway.Consultas);
    }

    [Fact]
    public async Task Notificacao_valida_com_pagamento_aprovado_libera_o_pedido()
    {
        var (f, pedido) = await ComPedidoAsync();
        f.Gateway.PagamentoDaNotificacao = "cob_1";
        f.Gateway.Cobrancas["cob_1"] = new SituacaoDaCobranca(EstadoDaCobranca.Aprovada, pedido.Total);

        await f.Confirmacao.ProcessarNotificacaoAsync(GatewayFalso.Notificacao(), Ct);

        Assert.Equal(StatusPedido.Pago, pedido.Status);
        Assert.Equal(f.Lgpd.Relogio.Agora, pedido.PagoEm);
    }

    [Fact]
    public async Task Notificacao_cujo_pagamento_o_provedor_nao_confirma_nao_libera_nada()
    {
        var (f, pedido) = await ComPedidoAsync();
        f.Gateway.PagamentoDaNotificacao = "cob_1";

        await f.Confirmacao.ProcessarNotificacaoAsync(GatewayFalso.Notificacao(), Ct);

        Assert.Equal(StatusPedido.AguardandoPagamento, pedido.Status);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(-1)]
    public async Task Valor_diferente_do_total_nao_libera(int diferenca)
    {
        var (f, pedido) = await ComPedidoAsync();
        f.Gateway.PagamentoDaNotificacao = "cob_1";
        f.Gateway.Cobrancas["cob_1"] = new SituacaoDaCobranca(EstadoDaCobranca.Aprovada, pedido.Total + diferenca);

        await f.Confirmacao.ProcessarNotificacaoAsync(GatewayFalso.Notificacao(), Ct);

        Assert.Equal(StatusPedido.AguardandoPagamento, pedido.Status);
    }

    [Fact]
    public async Task Notificacao_repetida_nao_muda_a_data_nem_salva_de_novo()
    {
        var (f, pedido) = await ComPedidoAsync();
        f.Gateway.PagamentoDaNotificacao = "cob_1";
        f.Gateway.Cobrancas["cob_1"] = new SituacaoDaCobranca(EstadoDaCobranca.Aprovada, pedido.Total);
        await f.Confirmacao.ProcessarNotificacaoAsync(GatewayFalso.Notificacao(), Ct);
        var pagoEm = pedido.PagoEm;
        var salvamentos = f.Lgpd.Unidade.Salvamentos;
        f.Lgpd.Relogio.Agora += TimeSpan.FromMinutes(5);

        await f.Confirmacao.ProcessarNotificacaoAsync(GatewayFalso.Notificacao(), Ct);

        Assert.Equal(pagoEm, pedido.PagoEm);
        Assert.Equal(salvamentos, f.Lgpd.Unidade.Salvamentos);
    }

    [Fact]
    public async Task Pagamento_desconhecido_ou_sem_id_responde_sem_erro()
    {
        var (f, pedido) = await ComPedidoAsync();

        f.Gateway.PagamentoDaNotificacao = "cob_que_nao_existe";
        await f.Confirmacao.ProcessarNotificacaoAsync(GatewayFalso.Notificacao(), Ct);
        f.Gateway.PagamentoDaNotificacao = null;
        await f.Confirmacao.ProcessarNotificacaoAsync(GatewayFalso.Notificacao(), Ct);

        Assert.Equal(StatusPedido.AguardandoPagamento, pedido.Status);
    }

    [Fact]
    public async Task Pagamento_recusado_cancela_o_pedido()
    {
        var (f, pedido) = await ComPedidoAsync();
        f.Gateway.PagamentoDaNotificacao = "cob_1";
        f.Gateway.Cobrancas["cob_1"] = new SituacaoDaCobranca(EstadoDaCobranca.Recusada, pedido.Total);

        await f.Confirmacao.ProcessarNotificacaoAsync(GatewayFalso.Notificacao(), Ct);

        Assert.Equal(StatusPedido.Cancelado, pedido.Status);
    }

    [Fact]
    public async Task Pedido_cancelado_nao_volta_a_ser_pago_mesmo_com_pagamento_aprovado()
    {
        var (f, pedido) = await ComPedidoAsync();
        pedido.Cancelar();
        f.Gateway.PagamentoDaNotificacao = "cob_1";
        f.Gateway.Cobrancas["cob_1"] = new SituacaoDaCobranca(EstadoDaCobranca.Aprovada, pedido.Total);

        await f.Confirmacao.ProcessarNotificacaoAsync(GatewayFalso.Notificacao(), Ct);

        Assert.Equal(StatusPedido.Cancelado, pedido.Status);
    }
}
