using System.Security.Claims;
using AcheiMinhaFoto.Domain.Usuarios;
using AcheiMinhaFoto.Infrastructure.Seguranca;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace AcheiMinhaFoto.Api.Autenticacao;

internal static class Politicas
{
    public const string GerenciarEventos = "gerenciar-eventos";
}

internal static class AutenticacaoSetup
{
    public static IServiceCollection AddAutenticacaoJwt(this IServiceCollection services)
    {
        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();

        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<IOptions<JwtOptions>>((bearer, jwt) =>
            {
                bearer.MapInboundClaims = false;
                bearer.Events = new JwtBearerEvents
                {
                    // WebSocket e SSE não conseguem enviar cabeçalho Authorization: o token vai na query, só no hub
                    OnMessageReceived = contexto =>
                    {
                        var token = contexto.Request.Query["access_token"];
                        if (!string.IsNullOrEmpty(token) && contexto.HttpContext.Request.Path.StartsWithSegments(Progresso.ProgressoHub.Rota))
                            contexto.Token = token;
                        return Task.CompletedTask;
                    },
                };
                bearer.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidIssuer = jwt.Value.Emissor,
                    ValidAudience = jwt.Value.Audiencia,
                    IssuerSigningKey = GeradorDeTokens.CriarChave(jwt.Value),
                    ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
                    ClockSkew = TimeSpan.FromSeconds(30),
                    NameClaimType = JwtRegisteredClaimNames.Sub,
                    RoleClaimType = GeradorDeTokens.ClaimPerfil,
                };
            });

        services.AddAuthorizationBuilder()
            // toda rota exige login, a menos que diga o contrário
            .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build())
            .AddPolicy(Politicas.GerenciarEventos, p => p.RequireRole(nameof(Perfil.Fotografo), nameof(Perfil.Admin)));

        return services;
    }

    public static Guid ObterId(this ClaimsPrincipal usuario) =>
        Guid.Parse(usuario.FindFirstValue(JwtRegisteredClaimNames.Sub)!);

    public static bool EhAdmin(this ClaimsPrincipal usuario) => usuario.IsInRole(nameof(Perfil.Admin));
}
