using System.Globalization;
using AcheiMinhaFoto.Application.Autenticacao;
using AcheiMinhaFoto.Application.Eventos;
using AcheiMinhaFoto.Application.Fotos;
using AcheiMinhaFoto.Application.Indexacao;
using AcheiMinhaFoto.Application.Lgpd;
using AcheiMinhaFoto.Application.Pedidos;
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
        services.AddScoped<ValidadorDeConsentimento>();
        services.AddScoped<ConsentimentoService>();
        services.AddScoped<BuscaPorSelfieService>();
        services.AddScoped<ExclusaoDoTitularService>();
        services.AddScoped<RetencaoDeBiometriaService>();
        services.AddScoped<ConfirmacaoDePagamentoService>();
        services.AddScoped<PedidoService>();
        services.AddScoped<PedidosVencidosService>();
        services.AddScoped<VendasService>();

        return services;
    }
}
