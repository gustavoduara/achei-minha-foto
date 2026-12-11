using AcheiMinhaFoto.Application.Indexacao;
using RabbitMQ.Client;

namespace AcheiMinhaFoto.Infrastructure.Mensageria;

/// <summary>
/// Exchange e filas da indexação (ADR 16). As filas de espera têm TTL e devolvem a mensagem para a fila
/// principal quando vence; a fila de mortas guarda o que esgotou as tentativas.
/// </summary>
public static class TopologiaDeIndexacao
{
    public const string Exchange = "indexacao";
    public const string FilaPrincipal = "indexacao.fotos";
    public const string FilaDeMortas = "indexacao.mortas";
    public const string ChavePrincipal = "fotos";
    public const string ChaveDeMortas = "mortas";

    public static string FilaDeEspera(TimeSpan espera) => $"indexacao.espera.{(long)espera.TotalSeconds}s";

    public static string ChaveDeEspera(TimeSpan espera) => $"espera.{(long)espera.TotalSeconds}s";

    /// <summary>Idempotente: pode ser chamado a cada conexão.</summary>
    public static async Task DeclararAsync(IChannel canal, PoliticaDeTentativas politica, CancellationToken ct)
    {
        await canal.ExchangeDeclareAsync(Exchange, ExchangeType.Direct, durable: true, autoDelete: false, cancellationToken: ct);

        // mensagem rejeitada sem retorno (ilegível) vai sozinha para a fila de mortas
        var argumentosDaPrincipal = new Dictionary<string, object?>
        {
            ["x-dead-letter-exchange"] = Exchange,
            ["x-dead-letter-routing-key"] = ChaveDeMortas,
        };
        await DeclararFilaAsync(canal, FilaPrincipal, ChavePrincipal, argumentosDaPrincipal, ct);
        await DeclararFilaAsync(canal, FilaDeMortas, ChaveDeMortas, argumentos: null, ct);

        foreach (var espera in politica.Esperas.Distinct())
        {
            var argumentos = new Dictionary<string, object?>
            {
                ["x-message-ttl"] = (int)espera.TotalMilliseconds,
                ["x-dead-letter-exchange"] = Exchange,
                ["x-dead-letter-routing-key"] = ChavePrincipal,
            };
            await DeclararFilaAsync(canal, FilaDeEspera(espera), ChaveDeEspera(espera), argumentos, ct);
        }
    }

    private static async Task DeclararFilaAsync(
        IChannel canal, string fila, string chave, Dictionary<string, object?>? argumentos, CancellationToken ct)
    {
        await canal.QueueDeclareAsync(fila, durable: true, exclusive: false, autoDelete: false, arguments: argumentos, cancellationToken: ct);
        await canal.QueueBindAsync(fila, Exchange, chave, cancellationToken: ct);
    }
}
