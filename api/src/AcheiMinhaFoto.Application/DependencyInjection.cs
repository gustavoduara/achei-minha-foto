using AcheiMinhaFoto.Application.Autenticacao;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;

namespace AcheiMinhaFoto.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddValidatorsFromAssembly(typeof(DependencyInjection).Assembly);
        services.AddScoped<AutenticacaoService>();

        return services;
    }
}
