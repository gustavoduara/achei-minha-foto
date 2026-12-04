using AcheiMinhaFoto.Application.Abstracoes;
using AcheiMinhaFoto.Domain.Usuarios;
using Microsoft.EntityFrameworkCore;

namespace AcheiMinhaFoto.Infrastructure.Persistencia.Repositorios;

internal sealed class RefreshTokenRepository(AppDbContext db) : IRefreshTokenRepository
{
    public Task<RefreshToken?> ObterPorHashAsync(string tokenHash, CancellationToken ct) =>
        db.Set<RefreshToken>().FirstOrDefaultAsync(t => t.TokenHash == tokenHash, ct);

    public async Task<bool> TentarConsumirAsync(Guid id, DateTimeOffset agora, CancellationToken ct) =>
        await db.Set<RefreshToken>()
            .Where(t => t.Id == id && t.RevogadoEm == null)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.RevogadoEm, agora), ct) == 1;

    public Task RevogarTodosDoUsuarioAsync(Guid usuarioId, DateTimeOffset agora, CancellationToken ct) =>
        db.Set<RefreshToken>()
            .Where(t => t.UsuarioId == usuarioId && t.RevogadoEm == null)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.RevogadoEm, agora), ct);

    public void Adicionar(RefreshToken token) => db.Add(token);
}
