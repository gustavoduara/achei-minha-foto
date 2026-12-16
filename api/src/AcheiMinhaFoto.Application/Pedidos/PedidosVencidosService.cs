using AcheiMinhaFoto.Application.Abstracoes;
using Microsoft.Extensions.Logging;

namespace AcheiMinhaFoto.Application.Pedidos;

/// <summary>
/// Fecha os pedidos cujo Pix venceu sem aviso do provedor: confirma os que foram pagos e cancela os demais.
/// Sem isso um webhook perdido deixaria um pedido pago como pendente, e um abandonado travaria a foto.
/// </summary>
public class PedidosVencidosService(
    IPedidoRepository pedidos,
    ConfirmacaoDePagamentoService confirmacao,
    TimeProvider relogio,
    ILogger<PedidosVencidosService> log)
{
    public const int PedidosPorExecucao = 100;

    /// <returns>Quantos pedidos foram conferidos.</returns>
    public async Task<int> ExecutarAsync(CancellationToken ct)
    {
        var limite = relogio.GetUtcNow() - ConfirmacaoDePagamentoService.FolgaParaCancelar;
        var vencidos = await pedidos.ListarAguardandoVencidosAsync(limite, PedidosPorExecucao, ct);

        var conferidos = 0;
        foreach (var pedido in vencidos)
        {
            try
            {
                await confirmacao.ConferirAsync(pedido, ct);
                conferidos++;
            }
            catch (Exception erro) when (!ct.IsCancellationRequested)
            {
                log.LogWarning(erro, "Não foi possível conferir o pedido {Pedido}; tenta de novo na próxima execução.", pedido.Id);
            }
        }

        return conferidos;
    }
}
