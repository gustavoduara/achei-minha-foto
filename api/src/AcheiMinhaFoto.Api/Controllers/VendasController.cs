using AcheiMinhaFoto.Api.Autenticacao;
using AcheiMinhaFoto.Application.Eventos;
using AcheiMinhaFoto.Application.Pedidos;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AcheiMinhaFoto.Api.Controllers;

/// <summary>O relatório de vendas do fotógrafo autenticado (o administrador vê todas).</summary>
[ApiController]
[Route("api/vendas")]
[Authorize(Policy = Politicas.GerenciarEventos)]
[Produces("application/json")]
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
[ProducesResponseType(StatusCodes.Status403Forbidden)]
public class VendasController(VendasService servico) : ControllerBase
{
    /// <summary>Totais, vendas por evento e a lista de pedidos pagos, do mais recente ao mais antigo.</summary>
    /// <remarks>Do comprador só aparece uma versão mascarada do e-mail.</remarks>
    [HttpGet]
    [ProducesResponseType<VendasResponse>(StatusCodes.Status200OK)]
    public async Task<ActionResult<VendasResponse>> Resumir(
        [FromQuery] int pagina = 1, [FromQuery] int tamanho = 20, CancellationToken ct = default) =>
        await servico.ResumirAsync(pagina, tamanho, new Solicitante(User.ObterId(), User.EhAdmin()), ct);
}
