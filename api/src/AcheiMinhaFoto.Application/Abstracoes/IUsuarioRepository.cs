using AcheiMinhaFoto.Domain.Usuarios;

namespace AcheiMinhaFoto.Application.Abstracoes;

public interface IUsuarioRepository
{
    Task<Usuario?> ObterPorIdAsync(Guid id, CancellationToken ct);
    Task<Usuario?> ObterPorEmailAsync(string email, CancellationToken ct);
    void Adicionar(Usuario usuario);
}
