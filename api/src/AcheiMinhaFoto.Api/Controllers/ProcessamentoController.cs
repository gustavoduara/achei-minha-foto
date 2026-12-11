using AcheiMinhaFoto.Api.Autenticacao;
using AcheiMinhaFoto.Application.Eventos;
using AcheiMinhaFoto.Application.Indexacao;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AcheiMinhaFoto.Api.Controllers;

/// <summary>Acompanhamento e reprocessamento da indexação das fotos de um evento.</summary>
[ApiController]
[Route("api/eventos/{eventoId:guid}")]
[Authorize(Policy = Politicas.GerenciarEventos)]
[Produces("application/json")]
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
[ProducesResponseType(StatusCodes.Status403Forbidden)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
public class ProcessamentoController(ProcessamentoDeFotosService servico) : ControllerBase
{
    private Solicitante Quem => new(User.ObterId(), User.EhAdmin());

    /// <summary>Contagem das fotos por estado: o ponto de partida do painel em tempo real.</summary>
    [HttpGet("processamento")]
    [ProducesResponseType<ResumoDoEvento>(StatusCodes.Status200OK)]
    public async Task<ActionResult<ResumoDoEvento>> Resumo(Guid eventoId, CancellationToken ct) =>
        await servico.ObterResumoAsync(eventoId, Quem, ct);

    /// <summary>Coloca de volta na fila todas as fotos do evento que falharam.</summary>
    [HttpPost("processamento/reprocessar")]
    [ProducesResponseType<ReprocessamentoResponse>(StatusCodes.Status200OK)]
    public async Task<ActionResult<ReprocessamentoResponse>> ReprocessarFalhas(Guid eventoId, CancellationToken ct) =>
        await servico.ReprocessarFalhasAsync(eventoId, Quem, ct);

    /// <summary>Coloca de volta na fila uma foto que falhou.</summary>
    [HttpPost("fotos/{fotoId:guid}/reprocessar")]
    [ProducesResponseType<ReprocessamentoResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<ReprocessamentoResponse>> Reprocessar(Guid eventoId, Guid fotoId, CancellationToken ct) =>
        await servico.ReprocessarFotoAsync(eventoId, fotoId, Quem, ct);
}
