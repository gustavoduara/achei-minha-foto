using Microsoft.OpenApi;

namespace AcheiMinhaFoto.Api.Inicializacao;

internal static class SwaggerSetup
{
    public static IServiceCollection AddDocumentacao(this IServiceCollection services)
    {
        services.AddSwaggerGen(options =>
        {
            options.SwaggerDoc("v1", new OpenApiInfo
            {
                Title = "Achei Minha Foto",
                Version = "v1",
                Description = "Faça login em /api/auth/login e informe o accessToken em Authorize.",
            });
            options.IncludeXmlComments(Path.Combine(AppContext.BaseDirectory, "AcheiMinhaFoto.Api.xml"), includeControllerXmlComments: true);
            options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
            {
                Type = SecuritySchemeType.Http,
                Scheme = "bearer",
                BearerFormat = "JWT",
            });
            options.AddSecurityRequirement(documento => new OpenApiSecurityRequirement
            {
                [new OpenApiSecuritySchemeReference("Bearer", documento)] = [],
            });
        });

        return services;
    }
}
