using AcheiMinhaFoto.Application.Abstracoes;
using AcheiMinhaFoto.Application.Comum;
using AcheiMinhaFoto.Domain.Comum;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace AcheiMinhaFoto.Infrastructure.Persistencia;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options), IUnidadeDeTrabalho
{
    public async Task SalvarAsync(CancellationToken ct)
    {
        try
        {
            await SaveChangesAsync(ct);
        }
        catch (DbUpdateException erro) when (erro.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            // duas requisições passaram pela verificação ao mesmo tempo; o índice único decidiu
            throw new ConflitoException("Este registro já existe.");
        }
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);

        // as chaves são geradas no domínio; sem isto o EF trataria um filho novo como já existente
        foreach (var entidade in modelBuilder.Model.GetEntityTypes()
                     .Where(tipo => tipo.ClrType.IsAssignableTo(typeof(Entidade))))
        {
            modelBuilder.Entity(entidade.ClrType).Property(nameof(Entidade.Id)).ValueGeneratedNever();
        }
    }
}
