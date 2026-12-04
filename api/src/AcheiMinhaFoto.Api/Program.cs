using System.Text.Json.Serialization;
using AcheiMinhaFoto.Api.Autenticacao;
using AcheiMinhaFoto.Api.Erros;
using AcheiMinhaFoto.Api.Inicializacao;
using AcheiMinhaFoto.Application;
using AcheiMinhaFoto.Infrastructure;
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
    .AddJsonOptions(options => options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter(allowIntegerValues: false)));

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

await app.InicializarBancoAsync();

app.Run();

// visível para os testes de integração
public partial class Program;
