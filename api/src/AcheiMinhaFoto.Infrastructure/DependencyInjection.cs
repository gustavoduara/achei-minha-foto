using System.Net.Http.Headers;
using AcheiMinhaFoto.Application.Abstracoes;
using AcheiMinhaFoto.Application.Pagamentos;
using AcheiMinhaFoto.Application.Indexacao;
using AcheiMinhaFoto.Infrastructure.Armazenamento;
using AcheiMinhaFoto.Infrastructure.Ia;
using AcheiMinhaFoto.Infrastructure.Imagens;
using AcheiMinhaFoto.Infrastructure.Lgpd;
using AcheiMinhaFoto.Infrastructure.Mensageria;
using AcheiMinhaFoto.Infrastructure.Pagamentos;
using AcheiMinhaFoto.Infrastructure.Persistencia;
using AcheiMinhaFoto.Infrastructure.Persistencia.Repositorios;
using AcheiMinhaFoto.Infrastructure.Seguranca;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;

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
        services.AddScoped<IConsentimentoRepository, ConsentimentoRepository>();
        services.AddScoped<IAuditoriaRepository, AuditoriaRepository>();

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

        services.AddOptions<IaOptions>()
            .BindConfiguration(IaOptions.Secao)
            .ValidateDataAnnotations()
            .ValidateOnStart();
        services.AddTransient<CorrelacaoHandler>();
        services.AddHttpClient<IServicoDeIa, ClienteDeIa>((provider, http) =>
        {
            var opcoes = provider.GetRequiredService<IOptions<IaOptions>>().Value;
            http.BaseAddress = new Uri(opcoes.Url.TrimEnd('/') + "/");
            http.Timeout = TimeSpan.FromSeconds(opcoes.TempoLimiteEmSegundos);
            http.DefaultRequestHeaders.Add("X-Api-Key", opcoes.ChaveApi);
        })
        .AddHttpMessageHandler<CorrelacaoHandler>();

        services.AddOptions<RabbitMqOptions>()
            .BindConfiguration(RabbitMqOptions.Secao)
            .ValidateDataAnnotations()
            .Validate(o => o.Esperas.Zip(o.Esperas.Skip(1)).All(p => p.Second >= p.First) && o.Esperas.All(s => s > 0),
                "As esperas de retentativa precisam ser positivas e não decrescentes.")
            .ValidateOnStart();
        services.AddSingleton<ConexaoRabbitMq>();
        services.AddSingleton<PublicadorDeIndexacao>();
        services.AddSingleton<IFilaDeIndexacao>(provider => provider.GetRequiredService<PublicadorDeIndexacao>());
        services.AddHostedService<ConsumidorDeIndexacao>();
        services.AddHostedService<VarreduraDeRecuperacao>();

        services.AddOptions<LgpdOptions>().BindConfiguration(LgpdOptions.Secao).ValidateDataAnnotations().ValidateOnStart();
        services.AddHostedService<RetencaoDeBiometriaJob>();
        services.AddHostedService<PedidosVencidosJob>();

        services.AddOptions<PagamentoOptions>()
            .BindConfiguration(PagamentoOptions.Secao)
            .ValidateOnStart();
        services.AddSingleton<IValidateOptions<PagamentoOptions>, ValidadorDeOpcoesDePagamento>();
        services.AddOptions<MercadoPagoOptions>().BindConfiguration(MercadoPagoOptions.Secao);
        services.AddScoped<IPedidoRepository, PedidoRepository>();
        services.AddScoped<GatewaySimulado>();
        services.AddScoped<ISimuladorDePagamento, SimuladorDePagamento>();
        services.AddHttpClient<GatewayMercadoPago>((provider, http) =>
        {
            var mp = provider.GetRequiredService<IOptions<MercadoPagoOptions>>().Value;
            http.BaseAddress = new Uri(mp.UrlBase.TrimEnd('/') + "/");
            http.Timeout = TimeSpan.FromSeconds(20);
            http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", mp.TokenDeAcesso);
        });
        // um só provedor por vez, escolhido na configuração
        services.AddScoped<IGatewayDePagamento>(provider =>
            provider.GetRequiredService<IOptions<PagamentoOptions>>().Value.Provedor == ProvedorDePagamento.MercadoPago
                ? provider.GetRequiredService<GatewayMercadoPago>()
                : provider.GetRequiredService<GatewaySimulado>());

        services.AddHttpClient(IaHealthCheck.Cliente, (provider, http) =>
        {
            http.BaseAddress = new Uri(provider.GetRequiredService<IOptions<IaOptions>>().Value.Url.TrimEnd('/') + "/");
            // a verificação precisa responder logo, mesmo com a IA travada
            http.Timeout = TimeSpan.FromSeconds(3);
        });
        services.AddHealthChecks()
            .AddDbContextCheck<AppDbContext>("postgres", tags: ["pronto"])
            .AddCheck<ArmazenamentoHealthCheck>("armazenamento", tags: ["pronto"])
            // sem o broker o upload continua e a varredura recupera as fotos: indica problema, não impede
            .AddCheck<RabbitMqHealthCheck>("rabbitmq", HealthStatus.Degraded, tags: ["pronto"])
            // sem a IA a busca falha, mas o resto continua funcionando
            .AddCheck<IaHealthCheck>("ia", HealthStatus.Degraded, tags: ["pronto"]);

        return services;
    }
}
