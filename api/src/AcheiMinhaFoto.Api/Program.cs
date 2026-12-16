using System.Text.Json.Serialization;
using AcheiMinhaFoto.Api.Autenticacao;
using AcheiMinhaFoto.Api.Erros;
using AcheiMinhaFoto.Api.Inicializacao;
using AcheiMinhaFoto.Api.Observabilidade;
using AcheiMinhaFoto.Api.Progresso;
using AcheiMinhaFoto.Api.Seguranca;
using AcheiMinhaFoto.Application.Indexacao;
using AcheiMinhaFoto.Application;
using AcheiMinhaFoto.Infrastructure;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.Mvc;
using Serilog;

var builder = WebApplication.CreateBuilder(args);
ConferenciaDeSegredos.Exigir(builder.Configuration, builder.Environment);

builder.Services.AddSerilog((_, log) => log
    .ReadFrom.Configuration(builder.Configuration)
    .Enrich.FromLogContext());

builder.Services.AddTelemetria(builder.Configuration);
builder.Services.AddDocumentacao();
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<TratadorDeExcecoes>();
builder.Services
    .AddControllers(options => options.Filters.Add<ValidacaoFilter>())
    .AddJsonOptions(options => options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter(allowIntegerValues: false)))
    // corpo mal formado: mesma resposta dos demais erros, sem detalhes do desserializador
    .ConfigureApiBehaviorOptions(options => options.InvalidModelStateResponseFactory = _ =>
        new BadRequestObjectResult(new ProblemDetails { Status = 400, Title = "O corpo ou os parâmetros da requisição são inválidos." }));

builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddAutenticacaoJwt();
builder.Services
    .AddSignalR()
    // mesma forma dos enums da API REST: texto, não número
    .AddJsonProtocol(options => options.PayloadSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddSingleton<INotificadorDeProgresso, NotificadorSignalR>();
builder.Services.AddLimitesDeRequisicao();
builder.Services.AddCorsDoFrontEnd(builder.Configuration);
builder.Services.AddProxyConfiavel(builder.Configuration);
builder.Services.AddHsts(opcoes => opcoes.MaxAge = TimeSpan.FromDays(365));

var app = builder.Build();

app.UseProxyConfiavel();
// antes do log de requisições, para a linha de conclusão já sair com o identificador
app.UseCorrelacao();
app.UseSerilogRequestLogging();
app.UseExceptionHandler();
app.UseCabecalhosDeSeguranca();
// o navegador só aceita HTTPS depois da primeira visita; o cabeçalho só é enviado em respostas HTTPS
if (!app.Environment.IsDevelopment())
    app.UseHsts();
app.UseStatusCodePages();
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseCors(CorsSetup.Politica);
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();
// o token expirado derruba a conexão; o cliente reconecta com um token novo
app.MapHub<ProgressoHub>(ProgressoHub.Rota, options => options.CloseOnAuthenticationExpiration = true);
// vivo: o processo responde; pronto: as dependências também
app.MapHealthChecks("/saude/viva", new HealthCheckOptions { Predicate = _ => false }).AllowAnonymous();
app.MapHealthChecks("/saude/pronta", new HealthCheckOptions { Predicate = c => c.Tags.Contains("pronto") }).AllowAnonymous();

await app.InicializarBancoAsync();

app.Run();

// visível para os testes de integração
public partial class Program;
