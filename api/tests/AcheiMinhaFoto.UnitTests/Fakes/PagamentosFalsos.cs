using AcheiMinhaFoto.Application.Abstracoes;
using AcheiMinhaFoto.Application.Pagamentos;
using AcheiMinhaFoto.Domain.Pedidos;

namespace AcheiMinhaFoto.UnitTests.Fakes;

internal sealed class PedidosEmMemoria : IPedidoRepository
{
    public List<Pedido> Todos { get; } = [];

    public Task<Pedido?> ObterPorIdAsync(Guid id, CancellationToken ct) => Task.FromResult(Todos.Find(p => p.Id == id));

    public Task<Pedido?> ObterPorCobrancaAsync(string provedor, string cobrancaId, CancellationToken ct) =>
        Task.FromResult(Todos.Find(p => p.Provedor == provedor && p.CobrancaId == cobrancaId));

    public void Adicionar(Pedido pedido) => Todos.Add(pedido);

    public Task<IReadOnlyList<Pedido>> ListarAguardandoVencidosAsync(DateTimeOffset antesDe, int limite, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<Pedido>>(
            [.. Todos.Where(p => p.Status == StatusPedido.AguardandoPagamento && p.ExpiraEm < antesDe).Take(limite)]);

    public Task<TotaisDeVendas> TotalizarAsync(Guid? fotografoId, CancellationToken ct) => throw new NotSupportedException();

    public Task<IReadOnlyList<VendasDoEvento>> TotalizarPorEventoAsync(Guid? fotografoId, CancellationToken ct) =>
        throw new NotSupportedException();

    public Task<Pagina<VendaListada>> ListarPagosAsync(Guid? fotografoId, int numero, int tamanho, CancellationToken ct) =>
        throw new NotSupportedException();
}

/// <summary>Um provedor que a gente controla: o teste decide o que ele "responde".</summary>
internal sealed class GatewayFalso : IGatewayDePagamento, ISimuladorDePagamento
{
    public string Nome => "falso";
    public bool Disponivel { get; set; } = true;
    public bool FalharAoCriar { get; set; }
    public bool AssinaturaValida { get; set; } = true;
    public string? PagamentoDaNotificacao { get; set; }
    public Dictionary<string, SituacaoDaCobranca> Cobrancas { get; } = [];
    public int Consultas { get; private set; }
    public List<NovaCobranca> Criadas { get; } = [];

    public Task<CobrancaCriada> CriarCobrancaPixAsync(NovaCobranca cobranca, CancellationToken ct)
    {
        if (FalharAoCriar)
            throw new HttpRequestException("provedor fora do ar");
        Criadas.Add(cobranca);
        var id = $"cob_{Criadas.Count}";
        Cobrancas[id] = new SituacaoDaCobranca(EstadoDaCobranca.Pendente, cobranca.Valor);
        return Task.FromResult(new CobrancaCriada(id, $"PIX-{id}"));
    }

    public Task<SituacaoDaCobranca?> ConsultarAsync(string idNoProvedor, CancellationToken ct)
    {
        Consultas++;
        return Task.FromResult(Cobrancas.TryGetValue(idNoProvedor, out var situacao) ? situacao : null);
    }

    public ResultadoDaNotificacao LerNotificacao(NotificacaoRecebida notificacao) =>
        new(AssinaturaValida, AssinaturaValida ? PagamentoDaNotificacao : null);

    public Task<NotificacaoRecebida> AprovarAsync(string idNoProvedor, CancellationToken ct)
    {
        Cobrancas[idNoProvedor] = Cobrancas[idNoProvedor] with { Estado = EstadoDaCobranca.Aprovada };
        PagamentoDaNotificacao = idNoProvedor;
        return Task.FromResult(Notificacao());
    }

    public static NotificacaoRecebida Notificacao() =>
        new("{}", new Dictionary<string, string>(), new Dictionary<string, string>());
}
