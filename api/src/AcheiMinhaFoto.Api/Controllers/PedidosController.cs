using AcheiMinhaFoto.Api.Seguranca;
using AcheiMinhaFoto.Application.Pedidos;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace AcheiMinhaFoto.Api.Controllers;

/// <summary>
/// O pedido do convidado. Quem não tem conta abre o pedido com o token devolvido na criação, enviado no
/// cabeçalho <c>X-Pedido</c>; token errado, de outro pedido ou pedido inexistente respondem todos 403.
/// </summary>
[ApiController]
[Route("api/publico/pedidos")]
[AllowAnonymous]
[EnableRateLimiting(LimitesDeRequisicao.PoliticaDePedidos)]
[Produces("application/json")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status429TooManyRequests)]
public class PedidosController(PedidoService servico) : ControllerBase
{
    public const string CabecalhoDoPedido = "X-Pedido";

    /// <summary>Situação do pedido; depois de pago, traz um link temporário de download por foto.</summary>
    /// <remarks>Os links vencem em 10 minutos; cada consulta gera links novos.</remarks>
    [HttpGet("{id:guid}")]
    [ProducesResponseType<PedidoResponse>(StatusCodes.Status200OK)]
    public async Task<ActionResult<PedidoResponse>> Obter(
        Guid id, [FromHeader(Name = CabecalhoDoPedido)] string? token, CancellationToken ct)
    {
        Response.Headers.CacheControl = "no-store";
        return await servico.ObterAsync(id, token, ct);
    }

    /// <summary>Pergunta ao provedor se o Pix foi pago, para quando o aviso (webhook) não chegou.</summary>
    [HttpPost("{id:guid}/conferencia")]
    [ProducesResponseType<PedidoResponse>(StatusCodes.Status200OK)]
    public async Task<ActionResult<PedidoResponse>> Conferir(
        Guid id, [FromHeader(Name = CabecalhoDoPedido)] string? token, CancellationToken ct)
    {
        Response.Headers.CacheControl = "no-store";
        return await servico.ConferirAsync(id, token, ct);
    }

    /// <summary>Faz de conta que o Pix foi pago. Só existe com o provedor simulado.</summary>
    [HttpPost("{id:guid}/simulacao")]
    [ProducesResponseType<PedidoResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PedidoResponse>> Simular(
        Guid id, [FromHeader(Name = CabecalhoDoPedido)] string? token, CancellationToken ct)
    {
        Response.Headers.CacheControl = "no-store";
        return await servico.SimularPagamentoAsync(id, token, ct);
    }
}
