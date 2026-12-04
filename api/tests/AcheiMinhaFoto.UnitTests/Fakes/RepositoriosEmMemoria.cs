using AcheiMinhaFoto.Application.Abstracoes;
using AcheiMinhaFoto.Domain.Usuarios;

namespace AcheiMinhaFoto.UnitTests.Fakes;

internal sealed class UnidadeEmMemoria : IUnidadeDeTrabalho
{
    public int Salvamentos { get; private set; }

    public Task SalvarAsync(CancellationToken ct)
    {
        Salvamentos++;
        return Task.CompletedTask;
    }
}

internal sealed class UsuariosEmMemoria : IUsuarioRepository
{
    public List<Usuario> Todos { get; } = [];

    public Task<Usuario?> ObterPorIdAsync(Guid id, CancellationToken ct) =>
        Task.FromResult(Todos.Find(u => u.Id == id));

    public Task<Usuario?> ObterPorEmailAsync(string email, CancellationToken ct) =>
        Task.FromResult(Todos.Find(u => u.Email == Usuario.NormalizarEmail(email)));

    public void Adicionar(Usuario usuario) => Todos.Add(usuario);
}

internal sealed class RefreshTokensEmMemoria : IRefreshTokenRepository
{
    public List<RefreshToken> Todos { get; } = [];

    public Task<RefreshToken?> ObterPorHashAsync(string tokenHash, CancellationToken ct) =>
        Task.FromResult(Todos.Find(t => t.TokenHash == tokenHash));

    public Task<bool> TentarConsumirAsync(Guid id, DateTimeOffset agora, CancellationToken ct)
    {
        var token = Todos.Find(t => t.Id == id && t.RevogadoEm is null);
        token?.Revogar(agora);
        return Task.FromResult(token is not null);
    }

    public Task RevogarTodosDoUsuarioAsync(Guid usuarioId, DateTimeOffset agora, CancellationToken ct)
    {
        Todos.FindAll(t => t.UsuarioId == usuarioId).ForEach(t => t.Revogar(agora));
        return Task.CompletedTask;
    }

    public void Adicionar(RefreshToken token) => Todos.Add(token);
}
