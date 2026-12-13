using AcheiMinhaFoto.Application.Abstracoes;
using AcheiMinhaFoto.Domain.Auditoria;

namespace AcheiMinhaFoto.Infrastructure.Persistencia.Repositorios;

internal sealed class AuditoriaRepository(AppDbContext db) : IAuditoriaRepository
{
    public void Adicionar(RegistroDeAuditoria registro) => db.Add(registro);
}
