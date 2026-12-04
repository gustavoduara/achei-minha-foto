using AcheiMinhaFoto.Application.Autenticacao;
using AcheiMinhaFoto.Application.Eventos;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;

namespace AcheiMinhaFoto.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddValidatorsFromAssembly(typeof(DependencyInjection).Assembly);
        services.AddScoped<AutenticacaoService>();
        services.AddScoped<EventoService>();

        return services;
    }
}
