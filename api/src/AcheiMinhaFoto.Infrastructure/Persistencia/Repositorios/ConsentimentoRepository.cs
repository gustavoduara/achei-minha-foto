using AcheiMinhaFoto.Application.Abstracoes;
using AcheiMinhaFoto.Domain.Consentimentos;
using Microsoft.EntityFrameworkCore;

namespace AcheiMinhaFoto.Infrastructure.Persistencia.Repositorios;

internal sealed class ConsentimentoRepository(AppDbContext db) : IConsentimentoRepository
{
    public Task<ConsentimentoLGPD?> ObterPorIdAsync(Guid id, CancellationToken ct) =>
        db.Set<ConsentimentoLGPD>().FirstOrDefaultAsync(c => c.Id == id, ct);

    public void Adicionar(ConsentimentoLGPD consentimento) => db.Add(consentimento);
}
