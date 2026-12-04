using AcheiMinhaFoto.Application.Abstracoes;
using AcheiMinhaFoto.Domain.Comum;
using Microsoft.EntityFrameworkCore;

namespace AcheiMinhaFoto.Infrastructure.Persistencia;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options), IUnidadeDeTrabalho
{
    public Task SalvarAsync(CancellationToken ct) => SaveChangesAsync(ct);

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
