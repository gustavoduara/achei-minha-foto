using AcheiMinhaFoto.Application.Pedidos;
using AcheiMinhaFoto.Domain.Fotos;
using AcheiMinhaFoto.UnitTests.Fakes;
using Microsoft.Extensions.Logging.Abstractions;

namespace AcheiMinhaFoto.UnitTests.Application;

/// <summary>Um evento publicado com consentimento, e o serviço de pedidos ligado a um provedor controlável.</summary>
internal sealed class PedidoFixture
{
    public readonly LgpdFixture Lgpd = new();
    public readonly PedidosEmMemoria Pedidos = new();
    public readonly GatewayFalso Gateway = new();
    public readonly ConfirmacaoDePagamentoService Confirmacao;
    public readonly PedidoService Servico;

    public PedidoFixture()
    {
        Confirmacao = new ConfirmacaoDePagamentoService(
            Pedidos, Gateway, Lgpd.Unidade, Lgpd.Relogio, NullLogger<ConfirmacaoDePagamentoService>.Instance);
        Servico = new PedidoService(
            Lgpd.Eventos, Lgpd.Fotos, Pedidos, Lgpd.Armazenamento, Gateway, Confirmacao, Lgpd.Validador,
            Lgpd.Unidade, Lgpd.Relogio, NullLogger<PedidoService>.Instance, Gateway);
    }

    public async Task<PedidoCriadoResponse> ComprarAsync(params Foto[] fotos) => await ComprarAsync(await ComprovanteAsync(), fotos);

    public Task<PedidoCriadoResponse> ComprarAsync(string comprovante, params Foto[] fotos) =>
        Servico.CriarAsync(Lgpd.Evento.CodigoAcesso, comprovante, new NovoPedidoRequest([.. fotos.Select(f => f.Id)], "ana@exemplo.com"), CancellationToken.None);

    public Task<string> ComprovanteAsync() => Lgpd.ComprovanteAsync();
}
