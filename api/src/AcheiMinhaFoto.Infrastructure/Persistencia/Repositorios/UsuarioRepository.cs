using AcheiMinhaFoto.Application.Abstracoes;
using AcheiMinhaFoto.Domain.Usuarios;
using Microsoft.EntityFrameworkCore;

namespace AcheiMinhaFoto.Infrastructure.Persistencia.Repositorios;

internal sealed class UsuarioRepository(AppDbContext db) : IUsuarioRepository
{
    public Task<Usuario?> ObterPorIdAsync(Guid id, CancellationToken ct) =>
        db.Set<Usuario>().FirstOrDefaultAsync(u => u.Id == id, ct);

    public Task<Usuario?> ObterPorEmailAsync(string email, CancellationToken ct)
    {
        var normalizado = Usuario.NormalizarEmail(email);
        return db.Set<Usuario>().FirstOrDefaultAsync(u => u.Email == normalizado, ct);
    }

    public void Adicionar(Usuario usuario) => db.Add(usuario);
}
