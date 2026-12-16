using AcheiMinhaFoto.Application.Abstracoes;
using AcheiMinhaFoto.Domain.Auditoria;
using AcheiMinhaFoto.Domain.Consentimentos;
using AcheiMinhaFoto.Domain.Eventos;
using AcheiMinhaFoto.Domain.Fotos;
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

internal sealed class EventosEmMemoria : IEventoRepository
{
    public List<Evento> Todos { get; } = [];

    public Task<Evento?> ObterPorIdAsync(Guid id, CancellationToken ct) =>
        Task.FromResult(Todos.Find(e => e.Id == id));

    public Task<Evento?> ObterPorCodigoAsync(string codigoAcesso, CancellationToken ct) =>
        Task.FromResult(Todos.Find(e => e.CodigoAcesso == codigoAcesso));

    public Task<IReadOnlyList<Evento>> ListarComBiometriaVencidaAsync(DateOnly hoje, int limite, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<Evento>>([.. Todos.Where(e => e.BiometriaVenceu(hoje)).OrderBy(e => e.Data).Take(limite)]);

    public Task<Pagina<Evento>> ListarAsync(Guid? fotografoId, int numero, int tamanho, CancellationToken ct)
    {
        var filtrados = Todos.Where(e => fotografoId is null || e.FotografoId == fotografoId).ToList();
        var itens = filtrados.Skip((numero - 1) * tamanho).Take(tamanho).ToList();
        return Task.FromResult(new Pagina<Evento>(itens, numero, tamanho, filtrados.Count));
    }

    public void Adicionar(Evento evento) => Todos.Add(evento);

    public void Remover(Evento evento) => Todos.Remove(evento);
}

internal sealed class FotosEmMemoria : IFotoRepository
{
    public List<Foto> Todas { get; } = [];
    public HashSet<Guid> Vendidas { get; } = [];
    public bool FalharAoAdicionar { get; set; }

    public Task<Foto?> ObterAsync(Guid eventoId, Guid fotoId, CancellationToken ct) =>
        Task.FromResult(Todas.Find(f => f.Id == fotoId && f.EventoId == eventoId));

    public Task<Foto?> ObterPorIdAsync(Guid fotoId, CancellationToken ct) =>
        Task.FromResult(Todas.Find(f => f.Id == fotoId));

    public Task<IReadOnlyList<Foto>> ListarIndexadasPorIdsAsync(Guid eventoId, IReadOnlyCollection<Guid> ids, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<Foto>>([.. Todas.Where(f => f.EventoId == eventoId && f.Status == StatusFoto.Indexada && ids.Contains(f.Id))]);

    public Task<IReadOnlyList<Foto>> ListarPorIdsAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<Foto>>([.. Todas.Where(f => ids.Contains(f.Id))]);

    public Task<IReadOnlyList<Foto>> ListarPorStatusAsync(Guid eventoId, StatusFoto status, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<Foto>>([.. Todas.Where(f => f.EventoId == eventoId && f.Status == status)]);

    public Task<IReadOnlyList<Foto>> ListarParaRecuperacaoAsync(
        DateTimeOffset pendentesAntesDe, DateTimeOffset processandoAntesDe, int limite, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<Foto>>([.. Todas
            .Where(f => (f.Status == StatusFoto.Pendente && f.StatusAlteradoEm < pendentesAntesDe)
                     || (f.Status == StatusFoto.Processando && f.StatusAlteradoEm < processandoAntesDe))
            .OrderBy(f => f.StatusAlteradoEm)
            .Take(limite)]);

    public Task<IReadOnlyDictionary<StatusFoto, int>> ContarPorStatusAsync(Guid eventoId, CancellationToken ct) =>
        Task.FromResult<IReadOnlyDictionary<StatusFoto, int>>(
            Todas.Where(f => f.EventoId == eventoId).GroupBy(f => f.Status).ToDictionary(g => g.Key, g => g.Count()));

    public Task<Pagina<Foto>> ListarAsync(Guid eventoId, int numero, int tamanho, CancellationToken ct)
    {
        var filtradas = Todas.Where(f => f.EventoId == eventoId).ToList();
        var itens = filtradas.Skip((numero - 1) * tamanho).Take(tamanho).ToList();
        return Task.FromResult(new Pagina<Foto>(itens, numero, tamanho, filtradas.Count));
    }

    public Task<IReadOnlyList<Foto>> ListarTodasAsync(Guid eventoId, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<Foto>>([.. Todas.Where(f => f.EventoId == eventoId)]);

    public HashSet<Guid> SemBiometria { get; } = [];

    public async Task<bool> PodeTerRostosAsync(Guid fotoId, CancellationToken ct) =>
        !SemBiometria.Contains(fotoId) && await ObterPorIdAsync(fotoId, ct) is not null;

    public Task RemoverPedidosCanceladosAsync(Guid fotoId, CancellationToken ct) => Task.CompletedTask;

    public Task<bool> EstaEmPedidoAsync(Guid fotoId, CancellationToken ct) => Task.FromResult(Vendidas.Contains(fotoId));

    public void Adicionar(Foto foto)
    {
        if (FalharAoAdicionar)
            throw new InvalidOperationException("falha simulada no banco");
        Todas.Add(foto);
    }

    public void Remover(Foto foto) => Todas.Remove(foto);
}

internal sealed class ConsentimentosEmMemoria : IConsentimentoRepository
{
    public List<ConsentimentoLGPD> Todos { get; } = [];

    public Task<ConsentimentoLGPD?> ObterPorIdAsync(Guid id, CancellationToken ct) =>
        Task.FromResult(Todos.Find(c => c.Id == id));

    public void Adicionar(ConsentimentoLGPD consentimento) => Todos.Add(consentimento);
}

internal sealed class AuditoriaEmMemoria : IAuditoriaRepository
{
    public List<RegistroDeAuditoria> Todos { get; } = [];

    public void Adicionar(RegistroDeAuditoria registro) => Todos.Add(registro);
}
