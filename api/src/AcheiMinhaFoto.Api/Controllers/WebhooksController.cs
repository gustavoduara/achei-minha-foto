using AcheiMinhaFoto.Application.Comum;
using AcheiMinhaFoto.Application.Pagamentos;
using AcheiMinhaFoto.Application.Pedidos;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace AcheiMinhaFoto.Api.Controllers;

/// <summary>
/// Onde o provedor avisa que um pagamento mudou. Não há login aqui: a prova de origem é a assinatura, e
/// mesmo com ela o aviso só diz <em>qual</em> pagamento mudou, o status é sempre relido no provedor.
/// </summary>
[ApiController]
[Route("api/webhooks/pagamentos")]
[AllowAnonymous]
[Produces("application/json")]
public class WebhooksController(ConfirmacaoDePagamentoService confirmacao, IGatewayDePagamento gateway) : ControllerBase
{
    private const int TamanhoMaximoDoCorpo = 16 * 1024;

    /// <summary>200 quando o aviso foi processado (ou é de algo que não nos diz respeito); 401 se a assinatura não confere.</summary>
    [HttpPost("{provedor}")]
    [CorpoCru]
    [RequestSizeLimit(TamanhoMaximoDoCorpo)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Receber(string provedor, CancellationToken ct)
    {
        // só o provedor em uso tem um segredo configurado: avisos "de" outro não têm como ser autênticos
        if (!string.Equals(provedor, gateway.Nome, StringComparison.OrdinalIgnoreCase))
            throw new NaoEncontradoException("Recurso não encontrado.");

        using var leitor = new StreamReader(Request.Body);
        var corpo = await leitor.ReadToEndAsync(ct);
        var cabecalhos = Request.Headers.ToDictionary(h => h.Key, h => h.Value.ToString(), StringComparer.OrdinalIgnoreCase);
        var consulta = Request.Query.ToDictionary(q => q.Key, q => q.Value.ToString(), StringComparer.OrdinalIgnoreCase);

        await confirmacao.ProcessarNotificacaoAsync(new NotificacaoRecebida(corpo, cabecalhos, consulta), ct);
        return Ok();
    }
}

/// <summary>
/// A assinatura vale sobre os bytes exatos do corpo. Com um tipo de formulário o MVC leria o corpo antes da
/// ação, e a conferência veria um corpo vazio; este filtro tira os leitores de formulário e deixa o corpo intacto.
/// </summary>
[AttributeUsage(AttributeTargets.Method)]
internal sealed class CorpoCruAttribute : Attribute, IResourceFilter
{
    public void OnResourceExecuting(ResourceExecutingContext context)
    {
        context.ValueProviderFactories.RemoveType<FormValueProviderFactory>();
        context.ValueProviderFactories.RemoveType<FormFileValueProviderFactory>();
        context.ValueProviderFactories.RemoveType<JQueryFormValueProviderFactory>();
    }

    public void OnResourceExecuted(ResourceExecutedContext context)
    {
    }
}
