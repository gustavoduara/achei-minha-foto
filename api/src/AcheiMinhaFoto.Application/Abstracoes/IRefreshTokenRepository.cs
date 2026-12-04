using AcheiMinhaFoto.Domain.Usuarios;

namespace AcheiMinhaFoto.Application.Abstracoes;

public interface IRefreshTokenRepository
{
    Task<RefreshToken?> ObterPorHashAsync(string tokenHash, CancellationToken ct);

    /// <summary>
    /// Marca o token como usado em uma única operação no banco.
    /// Retorna falso se outra requisição já o tinha revogado.
    /// </summary>
    Task<bool> TentarConsumirAsync(Guid id, DateTimeOffset agora, CancellationToken ct);

    Task RevogarTodosDoUsuarioAsync(Guid usuarioId, DateTimeOffset agora, CancellationToken ct);
    void Adicionar(RefreshToken token);
}
