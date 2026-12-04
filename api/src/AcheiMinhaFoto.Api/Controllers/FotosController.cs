using AcheiMinhaFoto.Api.Autenticacao;
using AcheiMinhaFoto.Application.Abstracoes;
using AcheiMinhaFoto.Application.Eventos;
using AcheiMinhaFoto.Application.Fotos;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AcheiMinhaFoto.Api.Controllers;

/// <summary>Fotos de um evento do fotógrafo autenticado.</summary>
[ApiController]
[Route("api/eventos/{eventoId:guid}/fotos")]
[Authorize(Policy = Politicas.GerenciarEventos)]
[Produces("application/json")]
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
[ProducesResponseType(StatusCodes.Status403Forbidden)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
public class FotosController(FotoService servico) : ControllerBase
{
    private Solicitante Quem => new(User.ObterId(), User.EhAdmin());

    /// <summary>Envia até 20 fotos JPEG, PNG ou WebP de até 15 MB cada.</summary>
    /// <remarks>A resposta informa quais arquivos foram aceitos e por que os demais foram recusados.</remarks>
    [HttpPost]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(LimitesDeUpload.BytesPorRequisicao)]
    [RequestFormLimits(MultipartBodyLengthLimit = LimitesDeUpload.BytesPorRequisicao)]
    [ProducesResponseType<EnvioResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<EnvioResponse>> Enviar(Guid eventoId, List<IFormFile> arquivos, CancellationToken ct) =>
        await servico.EnviarAsync(
            eventoId,
            [.. arquivos.Select(a => new ArquivoRecebido(a.FileName, a.Length, a.OpenReadStream))],
            Quem,
            ct);

    /// <summary>Lista as fotos com URLs temporárias da miniatura e da visualização.</summary>
    [HttpGet]
    [ProducesResponseType<Pagina<FotoResponse>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<Pagina<FotoResponse>>> Listar(
        Guid eventoId, [FromQuery] int pagina = 1, [FromQuery] int tamanho = 30, CancellationToken ct = default) =>
        await servico.ListarAsync(eventoId, pagina, tamanho, Quem, ct);

    /// <summary>Gera uma URL temporária para baixar o arquivo original.</summary>
    [HttpGet("{fotoId:guid}/original")]
    [ProducesResponseType<UrlTemporariaResponse>(StatusCodes.Status200OK)]
    public async Task<ActionResult<UrlTemporariaResponse>> Original(Guid eventoId, Guid fotoId, CancellationToken ct) =>
        await servico.ObterUrlDoOriginalAsync(eventoId, fotoId, Quem, ct);

    /// <summary>Exclui a foto e os arquivos dela.</summary>
    [HttpDelete("{fotoId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Excluir(Guid eventoId, Guid fotoId, CancellationToken ct)
    {
        await servico.ExcluirAsync(eventoId, fotoId, Quem, ct);
        return NoContent();
    }
}
