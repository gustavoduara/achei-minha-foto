using System.Text.Json.Serialization;
using AcheiMinhaFoto.Api.Autenticacao;
using AcheiMinhaFoto.Api.Erros;
using AcheiMinhaFoto.Api.Inicializacao;
using AcheiMinhaFoto.Application;
using AcheiMinhaFoto.Infrastructure;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.Mvc;
using Serilog;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddSerilog((_, log) => log
    .ReadFrom.Configuration(builder.Configuration)
    .Enrich.FromLogContext());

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

var app = builder.Build();

app.UseSerilogRequestLogging();
app.UseExceptionHandler();
app.UseStatusCodePages();
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();
// vivo: o processo responde; pronto: as dependências também
app.MapHealthChecks("/saude/viva", new HealthCheckOptions { Predicate = _ => false }).AllowAnonymous();
app.MapHealthChecks("/saude/pronta", new HealthCheckOptions { Predicate = c => c.Tags.Contains("pronto") }).AllowAnonymous();

await app.InicializarBancoAsync();

app.Run();

// visível para os testes de integração
public partial class Program;
