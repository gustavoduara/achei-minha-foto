namespace AcheiMinhaFoto.Application.Pagamentos;

public enum EstadoDaCobranca
{
    Pendente = 1,
    Aprovada = 2,

    /// <summary>Recusada, cancelada ou vencida no provedor: o dinheiro não vai chegar.</summary>
    Recusada = 3,
}

public record NovaCobranca(Guid PedidoId, decimal Valor, string Descricao, string EmailComprador, DateTimeOffset ExpiraEm);

public record CobrancaCriada(string IdNoProvedor, string PixCopiaECola);

/// <summary>O que o provedor diz hoje sobre uma cobrança: a única fonte aceita para liberar um pedido.</summary>
public record SituacaoDaCobranca(EstadoDaCobranca Estado, decimal Valor);

/// <summary>Uma notificação (webhook) como chegou, sem interpretação. Os nomes de cabeçalho não diferenciam maiúsculas.</summary>
public record NotificacaoRecebida(
    string Corpo, IReadOnlyDictionary<string, string> Cabecalhos, IReadOnlyDictionary<string, string> Consulta);

/// <param name="Autentica">A assinatura confere. Sem isto nada do resto vale.</param>
/// <param name="IdDoPagamento">Qual pagamento mudou; nulo quando a notificação não é de pagamento.</param>
public record ResultadoDaNotificacao(bool Autentica, string? IdDoPagamento);

/// <summary>O provedor de pagamento (ADR 9 e 20). A API só fala com esta interface.</summary>
public interface IGatewayDePagamento
{
    /// <summary>Identifica o provedor nos pedidos: "simulado" ou "mercadopago".</summary>
    string Nome { get; }

    Task<CobrancaCriada> CriarCobrancaPixAsync(NovaCobranca cobranca, CancellationToken ct);

    /// <returns>Nulo quando o provedor não conhece a cobrança.</returns>
    Task<SituacaoDaCobranca?> ConsultarAsync(string idNoProvedor, CancellationToken ct);

    /// <summary>Confere a assinatura e diz de qual pagamento se trata. Nunca confia no corpo para o status.</summary>
    ResultadoDaNotificacao LerNotificacao(NotificacaoRecebida notificacao);
}

/// <summary>Só existe com o provedor simulado: faz o papel de quem paga o Pix.</summary>
public interface ISimuladorDePagamento
{
    /// <summary>Falso com um provedor de verdade: ninguém paga por aqui.</summary>
    bool Disponivel { get; }

    /// <summary>Marca a cobrança como paga e devolve a notificação assinada que o provedor mandaria.</summary>
    Task<NotificacaoRecebida> AprovarAsync(string idNoProvedor, CancellationToken ct);
}
