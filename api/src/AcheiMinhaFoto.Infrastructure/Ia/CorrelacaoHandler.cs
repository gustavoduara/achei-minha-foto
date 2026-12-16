using AcheiMinhaFoto.Application.Comum;

namespace AcheiMinhaFoto.Infrastructure.Ia;

/// <summary>Leva o identificador da operação nas chamadas ao serviço de IA.</summary>
public sealed class CorrelacaoHandler : DelegatingHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        if (Correlacao.Atual is { } id)
        {
            request.Headers.Remove(Correlacao.Cabecalho);
            request.Headers.Add(Correlacao.Cabecalho, id);
        }

        return base.SendAsync(request, cancellationToken);
    }
}
