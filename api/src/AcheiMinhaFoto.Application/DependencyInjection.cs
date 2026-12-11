using System.Globalization;
using AcheiMinhaFoto.Application.Autenticacao;
using AcheiMinhaFoto.Application.Eventos;
using AcheiMinhaFoto.Application.Fotos;
using AcheiMinhaFoto.Application.Indexacao;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;

namespace AcheiMinhaFoto.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        // mensagens em português independentemente do idioma do servidor
        ValidatorOptions.Global.LanguageManager.Culture = new CultureInfo("pt-BR");
        services.AddValidatorsFromAssembly(typeof(DependencyInjection).Assembly);
        services.AddScoped<AutenticacaoService>();
        services.AddScoped<EventoService>();
        services.AddScoped<FotoService>();
        services.AddScoped<IndexadorDeFotos>();
        services.AddScoped<RecuperadorDeFotos>();
        services.AddScoped<ProcessamentoDeFotosService>();

        return services;
    }
}
