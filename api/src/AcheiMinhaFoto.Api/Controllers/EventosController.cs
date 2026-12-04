using AcheiMinhaFoto.Api.Autenticacao;
using AcheiMinhaFoto.Application.Abstracoes;
using AcheiMinhaFoto.Application.Eventos;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AcheiMinhaFoto.Api.Controllers;

/// <summary>Eventos do fotógrafo autenticado. O administrador acessa todos.</summary>
[ApiController]
[Route("api/eventos")]
[Authorize(Policy = Politicas.GerenciarEventos)]
[Produces("application/json")]
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
[ProducesResponseType(StatusCodes.Status403Forbidden)]
public class EventosController(EventoService servico) : ControllerBase
{
    private Solicitante Quem => new(User.ObterId(), User.EhAdmin());

    /// <summary>Lista os eventos, do mais recente para o mais antigo.</summary>
    [HttpGet]
    [ProducesResponseType<Pagina<EventoResponse>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<Pagina<EventoResponse>>> Listar(
        [FromQuery] int pagina = 1, [FromQuery] int tamanho = 20, CancellationToken ct = default) =>
        await servico.ListarAsync(pagina, tamanho, Quem, ct);

    /// <summary>Detalhes de um evento.</summary>
    [HttpGet("{id:guid}")]
    [ProducesResponseType<EventoResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<EventoResponse>> Obter(Guid id, CancellationToken ct) =>
        await servico.ObterAsync(id, Quem, ct);

    /// <summary>Cria um evento como rascunho e gera o código de acesso.</summary>
    [HttpPost]
    [ProducesResponseType<EventoResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<EventoResponse>> Criar(EventoRequest request, CancellationToken ct)
    {
        var evento = await servico.CriarAsync(request, Quem, ct);
        return CreatedAtAction(nameof(Obter), new { id = evento.Id }, evento);
    }

    /// <summary>Altera um evento que ainda não foi encerrado.</summary>
    [HttpPut("{id:guid}")]
    [ProducesResponseType<EventoResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<EventoResponse>> Atualizar(Guid id, EventoRequest request, CancellationToken ct) =>
        await servico.AtualizarAsync(id, request, Quem, ct);

    /// <summary>Abre o evento aos convidados.</summary>
    [HttpPost("{id:guid}/publicar")]
    [ProducesResponseType<EventoResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<EventoResponse>> Publicar(Guid id, CancellationToken ct) =>
        await servico.PublicarAsync(id, Quem, ct);

    /// <summary>Encerra o evento de forma definitiva.</summary>
    [HttpPost("{id:guid}/encerrar")]
    [ProducesResponseType<EventoResponse>(StatusCodes.Status200OK)]
    public async Task<ActionResult<EventoResponse>> Encerrar(Guid id, CancellationToken ct) =>
        await servico.EncerrarAsync(id, Quem, ct);

    /// <summary>Exclui um rascunho.</summary>
    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Excluir(Guid id, CancellationToken ct)
    {
        await servico.ExcluirAsync(id, Quem, ct);
        return NoContent();
    }
}
