using AcheiMinhaFoto.Application.Abstracoes;
using AcheiMinhaFoto.Domain.Usuarios;
using AcheiMinhaFoto.Infrastructure.Persistencia;
using Microsoft.EntityFrameworkCore;

namespace AcheiMinhaFoto.Api.Inicializacao;

internal static class InicializadorDeBanco
{
    /// <summary>
    /// Aplica as migrations quando Banco:AplicarMigrations está ligado e cria o
    /// administrador definido em AdminInicial, se ele ainda não existir.
    /// </summary>
    public static async Task InicializarBancoAsync(this WebApplication app)
    {
        await using var escopo = app.Services.CreateAsyncScope();
        var servicos = escopo.ServiceProvider;

        if (app.Configuration.GetValue<bool>("Banco:AplicarMigrations"))
            await servicos.GetRequiredService<AppDbContext>().Database.MigrateAsync();

        var email = app.Configuration["AdminInicial:Email"];
        var senha = app.Configuration["AdminInicial:Senha"];
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(senha))
            return;

        var usuarios = servicos.GetRequiredService<IUsuarioRepository>();
        if (await usuarios.ObterPorEmailAsync(email, CancellationToken.None) is not null)
            return;

        var hash = servicos.GetRequiredService<IHashDeSenha>().Gerar(senha);
        var agora = servicos.GetRequiredService<TimeProvider>().GetUtcNow();
        usuarios.Adicionar(Usuario.Criar("Administrador", email, hash, Perfil.Admin, agora));
        await servicos.GetRequiredService<IUnidadeDeTrabalho>().SalvarAsync(CancellationToken.None);
        app.Logger.LogInformation("Administrador inicial criado");
    }
}
