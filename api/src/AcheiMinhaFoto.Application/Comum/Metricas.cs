using System.Diagnostics.Metrics;

namespace AcheiMinhaFoto.Application.Comum;

/// <summary>Contadores do negócio. Sem um coletor configurado eles custam quase nada (ADR 21).</summary>
public static class Metricas
{
    public const string Nome = "AcheiMinhaFoto";

    private static readonly Meter Medidor = new(Nome);

    private static readonly Counter<long> Fotos = Medidor.CreateCounter<long>(
        "acheiminhafoto.fotos.processadas", "{foto}", "Fotos que terminaram a indexação, com sucesso ou não.");

    private static readonly Counter<long> Buscas = Medidor.CreateCounter<long>(
        "acheiminhafoto.buscas", "{busca}", "Buscas por selfie atendidas.");

    private static readonly Counter<long> Pedidos = Medidor.CreateCounter<long>(
        "acheiminhafoto.pedidos.pagos", "{pedido}", "Pedidos com pagamento confirmado.");

    public static void FotoIndexada() => Fotos.Add(1, new KeyValuePair<string, object?>("resultado", "indexada"));

    public static void FotoComFalha() => Fotos.Add(1, new KeyValuePair<string, object?>("resultado", "falha"));

    // o resultado da busca não vira rótulo: basta saber se achou alguma coisa
    public static void BuscaAtendida(bool achou) => Buscas.Add(1, new KeyValuePair<string, object?>("achou", achou));

    public static void PedidoPago() => Pedidos.Add(1);
}
