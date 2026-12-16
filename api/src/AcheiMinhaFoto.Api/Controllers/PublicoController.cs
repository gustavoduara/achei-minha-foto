using AcheiMinhaFoto.Api.Seguranca;
using AcheiMinhaFoto.Application.Lgpd;
using AcheiMinhaFoto.Application.Pedidos;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace AcheiMinhaFoto.Api.Controllers;

/// <summary>
/// Rotas do convidado, que não tem conta. O evento é identificado pelo código de acesso e a prova de que a
/// pessoa consentiu é o comprovante, enviado no cabeçalho <c>X-Consentimento</c>.
/// </summary>
[ApiController]
[Route("api/publico")]
[AllowAnonymous]
[EnableRateLimiting(LimitesDeRequisicao.PoliticaPublica)]
[Produces("application/json")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status429TooManyRequests)]
public class PublicoController(
    ConsentimentoService consentimentos,
    BuscaPorSelfieService busca,
    ExclusaoDoTitularService exclusao,
    PedidoService pedidos) : ControllerBase
{
    public const string CabecalhoDoConsentimento = "X-Consentimento";

    /// <summary>Nome, data e local do evento e o texto do termo, para mostrar antes do aceite.</summary>
    [HttpGet("eventos/{codigoAcesso}")]
    [ProducesResponseType<EventoPublicoResponse>(StatusCodes.Status200OK)]
    public async Task<ActionResult<EventoPublicoResponse>> Obter(string codigoAcesso, CancellationToken ct) =>
        await consentimentos.ObterEventoAsync(codigoAcesso, ct);

    /// <summary>Registra o aceite do termo de privacidade do evento e devolve o comprovante.</summary>
    /// <remarks>
    /// O comprovante aparece só nesta resposta e não pode ser recuperado: quem o perde não consegue revogar
    /// o consentimento por conta própria. O corpo da requisição é vazio; aceitar o termo é chamar esta rota.
    /// </remarks>
    [HttpPost("eventos/{codigoAcesso}/consentimentos")]
    [ProducesResponseType<ConsentimentoResponse>(StatusCodes.Status201Created)]
    public async Task<ActionResult<ConsentimentoResponse>> Consentir(string codigoAcesso, CancellationToken ct)
    {
        var resposta = await consentimentos.RegistrarAsync(codigoAcesso, ct);
        return StatusCode(StatusCodes.Status201Created, resposta);
    }

    /// <summary>Revoga o consentimento. Repetir não tem efeito.</summary>
    [HttpDelete("consentimentos")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> Revogar([FromHeader(Name = CabecalhoDoConsentimento)] string? comprovante, CancellationToken ct)
    {
        await consentimentos.RevogarAsync(comprovante, ct);
        return NoContent();
    }

    /// <summary>Encontra as fotos do evento em que a pessoa da selfie aparece.</summary>
    /// <remarks>
    /// A selfie é comparada em memória e descartada. As fotos vêm sempre com marca d'água.
    /// Sem comprovante válido para este evento a resposta é 403.
    /// </remarks>
    [HttpPost("eventos/{codigoAcesso}/busca")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(LimitesDeRequisicao.TamanhoMaximoDaRequisicaoComSelfie)]
    // o limiar em memória igual ao da requisição impede que a selfie vá para um arquivo temporário
    [RequestFormLimits(
        MultipartBodyLengthLimit = LimitesDeRequisicao.TamanhoMaximoDaRequisicaoComSelfie,
        MemoryBufferThreshold = (int)LimitesDeRequisicao.TamanhoMaximoDaRequisicaoComSelfie)]
    [ProducesResponseType<BuscaResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<BuscaResponse>> Buscar(
        string codigoAcesso,
        IFormFile selfie,
        [FromHeader(Name = CabecalhoDoConsentimento)] string? comprovante,
        CancellationToken ct)
    {
        Response.Headers.CacheControl = "no-store";
        return await busca.BuscarAsync(codigoAcesso, comprovante, new SelfieRecebida(selfie.Length, selfie.OpenReadStream), ct);
    }

    /// <summary>Cria um pedido de fotos do evento e a cobrança Pix.</summary>
    /// <remarks>
    /// Exige o comprovante do consentimento. O preço vem do evento, nunca do corpo. A resposta traz o token do
    /// pedido uma única vez: sem ele ninguém consegue abrir o pedido, nem quem tem o link da página.
    /// </remarks>
    [HttpPost("eventos/{codigoAcesso}/pedidos")]
    [ProducesResponseType<PedidoCriadoResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<PedidoCriadoResponse>> CriarPedido(
        string codigoAcesso,
        NovoPedidoRequest request,
        [FromHeader(Name = CabecalhoDoConsentimento)] string? comprovante,
        CancellationToken ct)
    {
        Response.Headers.CacheControl = "no-store";
        var criado = await pedidos.CriarAsync(codigoAcesso, comprovante, request, ct);
        return StatusCode(StatusCodes.Status201Created, criado);
    }

    /// <summary>Pede a exclusão dos próprios rostos do evento e revoga o consentimento.</summary>
    /// <remarks>Apaga só os rostos parecidos com a selfie; os de outras pessoas nas mesmas fotos continuam.</remarks>
    [HttpPost("eventos/{codigoAcesso}/exclusao")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(LimitesDeRequisicao.TamanhoMaximoDaRequisicaoComSelfie)]
    // o limiar em memória igual ao da requisição impede que a selfie vá para um arquivo temporário
    [RequestFormLimits(
        MultipartBodyLengthLimit = LimitesDeRequisicao.TamanhoMaximoDaRequisicaoComSelfie,
        MemoryBufferThreshold = (int)LimitesDeRequisicao.TamanhoMaximoDaRequisicaoComSelfie)]
    [ProducesResponseType<ExclusaoDoTitularResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<ExclusaoDoTitularResponse>> Excluir(
        string codigoAcesso,
        IFormFile selfie,
        [FromHeader(Name = CabecalhoDoConsentimento)] string? comprovante,
        CancellationToken ct)
    {
        Response.Headers.CacheControl = "no-store";
        return await exclusao.SolicitarAsync(codigoAcesso, comprovante, new SelfieRecebida(selfie.Length, selfie.OpenReadStream), ct);
    }
}
