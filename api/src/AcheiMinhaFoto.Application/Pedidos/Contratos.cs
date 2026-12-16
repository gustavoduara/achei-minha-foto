using AcheiMinhaFoto.Domain.Pedidos;
using FluentValidation;

namespace AcheiMinhaFoto.Application.Pedidos;

/// <summary>O cliente diz quais fotos quer e o e-mail; o preço nunca vem dele.</summary>
public record NovoPedidoRequest(IReadOnlyList<Guid> FotoIds, string Email);

public class NovoPedidoRequestValidator : AbstractValidator<NovoPedidoRequest>
{
    public NovoPedidoRequestValidator()
    {
        RuleFor(x => x.FotoIds).NotNull().Must(ids => ids is { Count: > 0 })
            .WithMessage("Escolha pelo menos uma foto.");
        RuleFor(x => x.FotoIds).Must(ids => ids is null || ids.Count <= Pedido.MaximoDeFotos)
            .WithMessage($"Escolha no máximo {Pedido.MaximoDeFotos} fotos por pedido.");
        RuleForEach(x => x.FotoIds).NotEmpty();
        RuleFor(x => x.Email).NotEmpty().EmailAddress().MaximumLength(150);
    }
}

public record ItemDoPedidoResponse(Guid FotoId, decimal Preco, string UrlMiniatura, string? UrlDownload);

/// <param name="PixCopiaECola">Só enquanto o pedido aguarda pagamento.</param>
/// <param name="Simulado">O provedor é o simulado: a tela pode oferecer o botão de pagar de mentira.</param>
/// <param name="ValidadeDosLinks">Quando os links de download deixam de valer; nulo antes do pagamento.</param>
public record PedidoResponse(
    Guid Id,
    StatusPedido Status,
    string EventoNome,
    decimal Total,
    DateTimeOffset ExpiraEm,
    string? PixCopiaECola,
    bool Simulado,
    DateTimeOffset? PagoEm,
    DateTimeOffset? ValidadeDosLinks,
    IReadOnlyList<ItemDoPedidoResponse> Itens);

/// <param name="Token">Devolvido uma única vez: é o que abre o pedido. Só o hash fica no banco.</param>
public record PedidoCriadoResponse(string Token, PedidoResponse Pedido);

public record VendaResponse(Guid PedidoId, string EventoNome, DateTimeOffset PagoEm, int Fotos, decimal Total, string Comprador);

public record VendasResponse(
    TotaisDeVendasResponse Totais, IReadOnlyList<VendasDoEventoResponse> PorEvento, Abstracoes.Pagina<VendaResponse> Pedidos);

public record TotaisDeVendasResponse(int Pedidos, int Fotos, decimal Receita);

public record VendasDoEventoResponse(Guid EventoId, string EventoNome, int Pedidos, int Fotos, decimal Receita);
