using System.Net;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace AcheiMinhaFoto.Api.Seguranca;

/// <summary>Limites de requisições por endereço IP: o tráfego público e o login são os alvos de abuso.</summary>
public class LimitesOptions
{
    public const string Secao = "Limites";

    /// <summary>Consentimento, busca e exclusão: a busca é cara (roda o modelo de IA) e a rota é anônima.</summary>
    public int PublicoPorMinuto { get; set; } = 20;

    /// <summary>Consulta do pedido, que a tela repete a cada poucos segundos até o Pix ser pago.</summary>
    public int PedidosPorMinuto { get; set; } = 120;

    /// <summary>Cadastro, login e renovação da sessão: dificulta adivinhar senhas.</summary>
    public int AutenticacaoPorMinuto { get; set; } = 10;

    /// <summary>Teto para todo o resto, só para conter laços descontrolados.</summary>
    public int GlobalPorMinuto { get; set; } = 600;
}

public static class LimitesDeRequisicao
{
    public const string PoliticaPublica = "publico";
    public const string PoliticaDeAutenticacao = "autenticacao";
    public const string PoliticaDePedidos = "pedidos";

    /// <summary>A selfie tem até 8 MB; o resto é folga para o multipart.</summary>
    public const long TamanhoMaximoDaRequisicaoComSelfie = 9 * 1024 * 1024;

    public static IServiceCollection AddLimitesDeRequisicao(this IServiceCollection services)
    {
        services.AddOptions<LimitesOptions>().BindConfiguration(LimitesOptions.Secao)
            .Validate(o => o.PublicoPorMinuto > 0 && o.AutenticacaoPorMinuto > 0 && o.PedidosPorMinuto > 0 && o.GlobalPorMinuto > 0, "Os limites precisam ser positivos.")
            .ValidateOnStart();

        services.AddRateLimiter(opcoes =>
        {
            opcoes.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            opcoes.OnRejected = async (contexto, ct) =>
            {
                if (contexto.Lease.TryGetMetadata(MetadataName.RetryAfter, out var espera))
                    contexto.HttpContext.Response.Headers.RetryAfter = ((int)Math.Ceiling(espera.TotalSeconds)).ToString();

                contexto.HttpContext.Response.StatusCode = StatusCodes.Status429TooManyRequests;
                await contexto.HttpContext.Response.WriteAsJsonAsync(
                    new ProblemDetails { Status = 429, Title = "Muitas requisições. Aguarde um pouco e tente de novo." }, ct);
            };

            // o limite global não conta as verificações de saúde, que o orquestrador faz o tempo todo
            opcoes.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(contexto =>
                contexto.Request.Path.StartsWithSegments("/saude")
                    ? RateLimitPartition.GetNoLimiter("saude")
                    : JanelaPorIp("global", contexto, o => o.GlobalPorMinuto));

            opcoes.AddPolicy(PoliticaPublica, contexto => JanelaPorIp(PoliticaPublica, contexto, o => o.PublicoPorMinuto));
            opcoes.AddPolicy(PoliticaDePedidos, contexto => JanelaPorIp(PoliticaDePedidos, contexto, o => o.PedidosPorMinuto));
            opcoes.AddPolicy(PoliticaDeAutenticacao, contexto => JanelaPorIp(PoliticaDeAutenticacao, contexto, o => o.AutenticacaoPorMinuto));
        });

        return services;
    }

    private static RateLimitPartition<string> JanelaPorIp(string politica, HttpContext contexto, Func<LimitesOptions, int> limite)
    {
        var opcoes = contexto.RequestServices.GetRequiredService<Microsoft.Extensions.Options.IOptions<LimitesOptions>>().Value;
        var ip = contexto.Connection.RemoteIpAddress ?? IPAddress.None;
        // IPv6: o /64 inteiro é de um mesmo assinante, então trocar o fim do endereço não escapa do limite
        var chave = ip.AddressFamily == System.Net.Sockets.AddressFamily.InterNetworkV6 ? Prefixo64(ip) : ip.ToString();
        return RateLimitPartition.GetFixedWindowLimiter($"{politica}:{chave}", _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = limite(opcoes),
            Window = TimeSpan.FromMinutes(1),
            QueueLimit = 0,
        });
    }

    private static string Prefixo64(IPAddress ip) => Convert.ToHexString(ip.GetAddressBytes().AsSpan(0, 8));
}
