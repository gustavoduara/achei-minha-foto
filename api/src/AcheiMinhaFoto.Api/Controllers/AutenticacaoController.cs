using AcheiMinhaFoto.Api.Autenticacao;
using AcheiMinhaFoto.Api.Seguranca;
using AcheiMinhaFoto.Application.Autenticacao;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace AcheiMinhaFoto.Api.Controllers;

/// <summary>Cadastro e sessão.</summary>
[ApiController]
[Route("api/auth")]
[EnableRateLimiting(LimitesDeRequisicao.PoliticaDeAutenticacao)]
[Produces("application/json")]
public class AutenticacaoController(AutenticacaoService servico) : ControllerBase
{
    /// <summary>Cria uma conta de fotógrafo ou convidado e já abre a sessão.</summary>
    [AllowAnonymous]
    [HttpPost("cadastro")]
    [ProducesResponseType<TokensResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<TokensResponse>> Cadastrar(CadastroRequest request, CancellationToken ct) =>
        StatusCode(StatusCodes.Status201Created, await servico.CadastrarAsync(request, ct));

    /// <summary>Entra com e-mail e senha.</summary>
    [AllowAnonymous]
    [HttpPost("login")]
    [ProducesResponseType<TokensResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<TokensResponse>> Entrar(LoginRequest request, CancellationToken ct) =>
        await servico.EntrarAsync(request, ct);

    /// <summary>Troca o refresh token por um novo par de tokens. O anterior deixa de valer.</summary>
    [AllowAnonymous]
    [HttpPost("refresh")]
    [ProducesResponseType<TokensResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<TokensResponse>> Renovar(RefreshRequest request, CancellationToken ct) =>
        await servico.RenovarAsync(request, ct);

    /// <summary>Revoga o refresh token informado.</summary>
    [AllowAnonymous]
    [HttpPost("logout")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Sair(RefreshRequest request, CancellationToken ct)
    {
        await servico.SairAsync(request, ct);
        return NoContent();
    }

    /// <summary>Dados de quem está autenticado.</summary>
    [HttpGet("eu")]
    [ProducesResponseType<UsuarioResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<UsuarioResponse>> Eu(CancellationToken ct) =>
        await servico.ObterAsync(User.ObterId(), ct);
}
