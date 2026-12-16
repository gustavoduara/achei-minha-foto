using AcheiMinhaFoto.Application.Abstracoes;
using AcheiMinhaFoto.Application.Comum;
using AcheiMinhaFoto.Application.Pagamentos;
using AcheiMinhaFoto.Domain.Pedidos;
using Microsoft.Extensions.Logging;

namespace AcheiMinhaFoto.Application.Pedidos;

/// <summary>
/// Decide se um pedido foi pago. O webhook só avisa <em>que</em> algo mudou: o status e o valor vêm
/// sempre da consulta ao provedor, então uma notificação forjada, repetida ou fora de ordem não libera nada.
/// </summary>
public class ConfirmacaoDePagamentoService(
    IPedidoRepository pedidos,
    IGatewayDePagamento gateway,
    IUnidadeDeTrabalho unidade,
    TimeProvider relogio,
    ILogger<ConfirmacaoDePagamentoService> log)
{
    /// <summary>
    /// Depois de a cobrança vencer, o provedor ainda pode estar fechando a conta. Esta folga evita
    /// cancelar um pedido que acaba de ser pago.
    /// </summary>
    public static readonly TimeSpan FolgaParaCancelar = TimeSpan.FromMinutes(5);

    public async Task ProcessarNotificacaoAsync(NotificacaoRecebida notificacao, CancellationToken ct)
    {
        var lida = gateway.LerNotificacao(notificacao);
        if (!lida.Autentica)
            throw new NaoAutorizadoException("Assinatura inválida.");
        if (lida.IdDoPagamento is null)
            return;

        var pedido = await pedidos.ObterPorCobrancaAsync(gateway.Nome, lida.IdDoPagamento, ct);
        if (pedido is null)
        {
            // 200 mesmo assim: o provedor repetiria para sempre e não há o que corrigir do nosso lado
            log.LogWarning("Notificação de pagamento {Pagamento} sem pedido correspondente.", lida.IdDoPagamento);
            return;
        }

        await ConferirAsync(pedido, ct);
    }

    /// <summary>Pergunta ao provedor e aplica o resultado. Falha do provedor sobe: o webhook responde 5xx e ele repete.</summary>
    public async Task ConferirAsync(Pedido pedido, CancellationToken ct)
    {
        if (pedido.Status == StatusPedido.Pago)
            return;
        if (pedido.CobrancaId is null)
        {
            // a criação da cobrança se perdeu no caminho: depois de vencido não há o que esperar
            if (pedido.Status == StatusPedido.AguardandoPagamento && pedido.Expirou(relogio.GetUtcNow() - FolgaParaCancelar))
            {
                pedido.Cancelar();
                await unidade.SalvarAsync(ct);
            }

            return;
        }

        var situacao = await gateway.ConsultarAsync(pedido.CobrancaId, ct);
        if (situacao is null)
        {
            log.LogWarning("O provedor não conhece a cobrança {Cobranca} do pedido {Pedido}.", pedido.CobrancaId, pedido.Id);
            return;
        }

        var agora = relogio.GetUtcNow();
        if (pedido.Status == StatusPedido.Cancelado)
        {
            if (situacao.Estado == EstadoDaCobranca.Aprovada)
                log.LogError("Pagamento aprovado para o pedido {Pedido}, que já estava cancelado: reembolsar à mão.", pedido.Id);
            return;
        }

        switch (situacao.Estado)
        {
            case EstadoDaCobranca.Aprovada when situacao.Valor != pedido.Total:
                // pagar menos não libera nada; fica registrado para conferência
                log.LogError(
                    "Pagamento do pedido {Pedido} aprovado com valor {Pago}, diferente do total {Total}: não liberado.",
                    pedido.Id, situacao.Valor, pedido.Total);
                return;
            case EstadoDaCobranca.Aprovada:
                if (pedido.ConfirmarPagamento(agora))
                {
                    await unidade.SalvarAsync(ct);
                    Metricas.PedidoPago();
                    log.LogInformation("Pedido {Pedido} pago ({Total}).", pedido.Id, pedido.Total);
                }

                return;
            case EstadoDaCobranca.Recusada:
                pedido.Cancelar();
                await unidade.SalvarAsync(ct);
                return;
            default:
                if (pedido.Expirou(agora - FolgaParaCancelar))
                {
                    pedido.Cancelar();
                    await unidade.SalvarAsync(ct);
                }

                return;
        }
    }
}
