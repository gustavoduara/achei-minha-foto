using AcheiMinhaFoto.Application.Abstracoes;
using AcheiMinhaFoto.Infrastructure.Armazenamento;
using AcheiMinhaFoto.Infrastructure.Imagens;
using AcheiMinhaFoto.Infrastructure.Persistencia;
using AcheiMinhaFoto.Infrastructure.Persistencia.Repositorios;
using AcheiMinhaFoto.Infrastructure.Seguranca;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace AcheiMinhaFoto.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        // a leitura é adiada para que os testes possam substituir a configuração
        services.AddDbContext<AppDbContext>(options => options
            .UseNpgsql(configuration.GetConnectionString("Postgres")
                ?? throw new InvalidOperationException("Defina a variável ConnectionStrings__Postgres."))
            .UseSnakeCaseNamingConvention());

        services.AddScoped<IUnidadeDeTrabalho>(provider => provider.GetRequiredService<AppDbContext>());
        services.AddScoped<IUsuarioRepository, UsuarioRepository>();
        services.AddScoped<IRefreshTokenRepository, RefreshTokenRepository>();
        services.AddScoped<IEventoRepository, EventoRepository>();
        services.AddScoped<IFotoRepository, FotoRepository>();

        services.AddSingleton<IHashDeSenha, HashDeSenha>();
        services.AddSingleton<IGeradorDeTokens, GeradorDeTokens>();
        services.AddSingleton(TimeProvider.System);
        services.AddOptions<JwtOptions>()
            .BindConfiguration(JwtOptions.Secao)
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddSingleton<IProcessadorDeImagem, ProcessadorDeImagem>();
        services.AddSingleton<IArmazenamento, ArmazenamentoS3>();
        services.AddOptions<ArmazenamentoOptions>()
            .BindConfiguration(ArmazenamentoOptions.Secao)
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddHealthChecks()
            .AddDbContextCheck<AppDbContext>("postgres", tags: ["pronto"])
            .AddCheck<ArmazenamentoHealthCheck>("armazenamento", tags: ["pronto"]);

        return services;
    }
}
