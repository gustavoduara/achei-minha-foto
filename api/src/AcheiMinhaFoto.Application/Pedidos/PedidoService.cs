using AcheiMinhaFoto.Application.Abstracoes;
using AcheiMinhaFoto.Application.Comum;
using AcheiMinhaFoto.Application.Fotos;
using AcheiMinhaFoto.Application.Lgpd;
using AcheiMinhaFoto.Application.Pagamentos;
using AcheiMinhaFoto.Domain.Eventos;
using AcheiMinhaFoto.Domain.Pedidos;
using Microsoft.Extensions.Logging;

namespace AcheiMinhaFoto.Application.Pedidos;

/// <summary>A compra do convidado, que não tem conta: o pedido se abre pelo token devolvido na criação.</summary>
public class PedidoService(
    IEventoRepository eventos,
    IFotoRepository fotos,
    IPedidoRepository pedidos,
    IArmazenamento armazenamento,
    IGatewayDePagamento gateway,
    ConfirmacaoDePagamentoService confirmacao,
    ValidadorDeConsentimento validador,
    IUnidadeDeTrabalho unidade,
    TimeProvider relogio,
    ILogger<PedidoService> log,
    ISimuladorDePagamento simulador)
{
    public static readonly TimeSpan ValidadeDaCobranca = TimeSpan.FromMinutes(30);
    public static readonly TimeSpan ValidadeDoDownload = TimeSpan.FromMinutes(10);
    public const string MensagemDeNegacao = "Pedido não encontrado ou link inválido.";

    public async Task<PedidoCriadoResponse> CriarAsync(
        string codigoAcesso, string? comprovante, NovoPedidoRequest request, CancellationToken ct)
    {
        var evento = await eventos.ObterPorCodigoAsync(CodigoAcesso.Normalizar(codigoAcesso), ct);
        if (evento is not { AceitaBusca: true })
            throw new NaoEncontradoException("Evento não encontrado.");

        // comprar sai do mesmo fluxo da busca: sem consentimento ativo não há como chegar às fotos
        await validador.ValidarAsync(comprovante, evento.Id, exigirAtivo: true, ct);

        var ids = request.FotoIds.Distinct().ToArray();
        var escolhidas = await fotos.ListarIndexadasPorIdsAsync(evento.Id, ids, ct);
        if (escolhidas.Count != ids.Length)
            throw new Domain.Comum.RegraDeNegocioException("Algumas das fotos escolhidas não estão disponíveis para compra.");

        var (segredo, hash) = Lgpd.Comprovante.NovoSegredo();
        var agora = relogio.GetUtcNow();
        var pedido = Pedido.Criar(evento, escolhidas, request.Email, hash, ValidadeDaCobranca, agora);
        pedidos.Adicionar(pedido);
        // salvo antes de cobrar: se o webhook chegar logo, o pedido já existe
        await unidade.SalvarAsync(ct);

        CobrancaCriada cobranca;
        try
        {
            cobranca = await gateway.CriarCobrancaPixAsync(
                new NovaCobranca(pedido.Id, pedido.Total, DescricaoDaCobranca(evento), pedido.EmailComprador, pedido.ExpiraEm), ct);
        }
        // o tempo esgotado do provedor também chega como cancelamento, mas não foi o cliente que desistiu
        catch (Exception erro) when (!ct.IsCancellationRequested)
        {
            log.LogError(erro, "Não foi possível criar a cobrança do pedido {Pedido}.", pedido.Id);
            pedido.Cancelar();
            await unidade.SalvarAsync(ct);
            throw new ServicoIndisponivelException("O pagamento está indisponível agora. Tente novamente em instantes.");
        }

        pedido.RegistrarCobranca(gateway.Nome, cobranca.IdNoProvedor, cobranca.PixCopiaECola);
        await unidade.SalvarAsync(ct);

        return new PedidoCriadoResponse(
            Lgpd.Comprovante.Montar(pedido.Id, segredo), await ResponderAsync(pedido, evento, ct));
    }

    public async Task<PedidoResponse> ObterAsync(Guid id, string? token, CancellationToken ct)
    {
        var pedido = await AbrirAsync(id, token, ct);
        // o pedido venceu sem o webhook: pergunta ao provedor antes de mostrar um Pix que já não vale
        if (pedido.Expirou(relogio.GetUtcNow()))
            await confirmacao.ConferirAsync(pedido, ct);
        return await ResponderAsync(pedido, ct);
    }

    /// <summary>Rede de segurança para quando o webhook não chega (por exemplo, sem URL pública).</summary>
    public async Task<PedidoResponse> ConferirAsync(Guid id, string? token, CancellationToken ct)
    {
        var pedido = await AbrirAsync(id, token, ct);
        if (pedido.Status == StatusPedido.AguardandoPagamento)
            await confirmacao.ConferirAsync(pedido, ct);
        return await ResponderAsync(pedido, ct);
    }

    /// <summary>Faz de conta que o Pix foi pago, pelo mesmo caminho do webhook de verdade.</summary>
    public async Task<PedidoResponse> SimularPagamentoAsync(Guid id, string? token, CancellationToken ct)
    {
        var pedido = await AbrirAsync(id, token, ct);
        if (!simulador.Disponivel || pedido.CobrancaId is null || pedido.Provedor != gateway.Nome)
            throw new NaoEncontradoException("Recurso não encontrado.");

        var notificacao = await simulador.AprovarAsync(pedido.CobrancaId, ct);
        await confirmacao.ProcessarNotificacaoAsync(notificacao, ct);
        return await ResponderAsync(pedido, ct);
    }

    /// <summary>Token ausente, malformado, de outro pedido ou com segredo errado recebem a mesma resposta.</summary>
    private async Task<Pedido> AbrirAsync(Guid id, string? token, CancellationToken ct)
    {
        if (!Lgpd.Comprovante.TentarLer(token, out var idDoToken, out var hash) || idDoToken != id)
            throw new AcessoNegadoException(MensagemDeNegacao);

        var pedido = await pedidos.ObterPorIdAsync(id, ct);
        if (pedido is null || !pedido.ConfereCom(hash))
            throw new AcessoNegadoException(MensagemDeNegacao);
        return pedido;
    }

    private async Task<PedidoResponse> ResponderAsync(Pedido pedido, CancellationToken ct) =>
        await ResponderAsync(
            pedido,
            await eventos.ObterPorIdAsync(pedido.EventoId, ct) ?? throw new NaoEncontradoException("Evento não encontrado."),
            ct);

    private async Task<PedidoResponse> ResponderAsync(Pedido pedido, Evento evento, CancellationToken ct)
    {
        var pago = pedido.Status == StatusPedido.Pago;
        var daFoto = (await fotos.ListarPorIdsAsync([.. pedido.Itens.Select(i => i.FotoId)], ct)).ToDictionary(f => f.Id);

        var itens = pedido.Itens.Select(item =>
        {
            var foto = daFoto[item.FotoId];
            return new ItemDoPedidoResponse(
                item.FotoId,
                item.Preco,
                armazenamento.GerarUrlTemporaria(Repositorio.Miniaturas, foto.ChaveMiniatura, FotoService.ValidadeDasUrls),
                // o original só tem URL depois de pago, e ela vence rápido; cada consulta gera outra
                pago
                    ? armazenamento.GerarUrlTemporaria(Repositorio.Originais, foto.ChaveOriginal, ValidadeDoDownload, foto.NomeOriginal)
                    : null);
        }).ToArray();

        return new PedidoResponse(
            pedido.Id,
            pedido.Status,
            evento.Nome,
            pedido.Total,
            pedido.ExpiraEm,
            pedido.Status == StatusPedido.AguardandoPagamento ? pedido.PixCopiaECola : null,
            simulador.Disponivel && pedido.Provedor == gateway.Nome,
            pedido.PagoEm,
            pago ? relogio.GetUtcNow() + ValidadeDoDownload : null,
            itens);
    }

    private static string DescricaoDaCobranca(Evento evento)
    {
        var texto = $"Fotos - {evento.Nome}";
        return texto.Length <= 60 ? texto : texto[..60];
    }
}
