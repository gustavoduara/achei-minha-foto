using AcheiMinhaFoto.Application.Abstracoes;
using AcheiMinhaFoto.Domain.Eventos;
using AcheiMinhaFoto.Domain.Fotos;
using AcheiMinhaFoto.Domain.Pedidos;
using Microsoft.EntityFrameworkCore;

namespace AcheiMinhaFoto.Infrastructure.Persistencia.Repositorios;

internal sealed class FotoRepository(AppDbContext db) : IFotoRepository
{
    public Task<Foto?> ObterAsync(Guid eventoId, Guid fotoId, CancellationToken ct) =>
        db.Set<Foto>().FirstOrDefaultAsync(f => f.Id == fotoId && f.EventoId == eventoId, ct);

    public Task<Foto?> ObterPorIdAsync(Guid fotoId, CancellationToken ct) =>
        db.Set<Foto>().FirstOrDefaultAsync(f => f.Id == fotoId, ct);

    public async Task<IReadOnlyList<Foto>> ListarIndexadasPorIdsAsync(Guid eventoId, IReadOnlyCollection<Guid> ids, CancellationToken ct) =>
        await db.Set<Foto>().AsNoTracking()
            .Where(f => f.EventoId == eventoId && f.Status == StatusFoto.Indexada && ids.Contains(f.Id))
            .ToListAsync(ct);

    public async Task<IReadOnlyList<Foto>> ListarPorStatusAsync(Guid eventoId, StatusFoto status, CancellationToken ct) =>
        await db.Set<Foto>().Where(f => f.EventoId == eventoId && f.Status == status).OrderBy(f => f.CriadoEm).ToListAsync(ct);

    public async Task<IReadOnlyList<Foto>> ListarParaRecuperacaoAsync(
        DateTimeOffset pendentesAntesDe, DateTimeOffset processandoAntesDe, int limite, CancellationToken ct) =>
        await db.Set<Foto>()
            .Where(f => (f.Status == StatusFoto.Pendente && f.StatusAlteradoEm < pendentesAntesDe)
                     || (f.Status == StatusFoto.Processando && f.StatusAlteradoEm < processandoAntesDe))
            .OrderBy(f => f.StatusAlteradoEm)
            .Take(limite)
            .ToListAsync(ct);

    public async Task<IReadOnlyDictionary<StatusFoto, int>> ContarPorStatusAsync(Guid eventoId, CancellationToken ct) =>
        await db.Set<Foto>().AsNoTracking()
            .Where(f => f.EventoId == eventoId)
            .GroupBy(f => f.Status)
            .Select(g => new { g.Key, Total = g.Count() })
            .ToDictionaryAsync(x => x.Key, x => x.Total, ct);

    public async Task<Pagina<Foto>> ListarAsync(Guid eventoId, int numero, int tamanho, CancellationToken ct)
    {
        var consulta = db.Set<Foto>().AsNoTracking().Where(f => f.EventoId == eventoId);
        var total = await consulta.CountAsync(ct);
        var itens = await consulta
            .OrderBy(f => f.CriadoEm).ThenBy(f => f.Id)
            .Skip((numero - 1) * tamanho)
            .Take(tamanho)
            .ToListAsync(ct);

        return new Pagina<Foto>(itens, numero, tamanho, total);
    }

    public async Task<IReadOnlyList<Foto>> ListarTodasAsync(Guid eventoId, CancellationToken ct) =>
        await db.Set<Foto>().AsNoTracking().Where(f => f.EventoId == eventoId).ToListAsync(ct);

    public async Task<IReadOnlyList<Foto>> ListarPorIdsAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct) =>
        await db.Set<Foto>().AsNoTracking().Where(f => ids.Contains(f.Id)).ToListAsync(ct);

    public Task<bool> EstaEmPedidoAsync(Guid fotoId, CancellationToken ct) =>
        db.Set<Pedido>().AnyAsync(p => p.Status != StatusPedido.Cancelado && p.Itens.Any(i => i.FotoId == fotoId), ct);

    public async Task RemoverPedidosCanceladosAsync(Guid fotoId, CancellationToken ct) =>
        db.RemoveRange(await db.Set<Pedido>().Include(p => p.Itens)
            .Where(p => p.Status == StatusPedido.Cancelado && p.Itens.Any(i => i.FotoId == fotoId))
            .ToListAsync(ct));

    public Task<bool> PodeTerRostosAsync(Guid fotoId, CancellationToken ct) =>
        db.Set<Foto>().AsNoTracking().AnyAsync(
            f => f.Id == fotoId && db.Set<Evento>().Any(e => e.Id == f.EventoId && e.BiometriaExcluidaEm == null), ct);

    public void Adicionar(Foto foto) => db.Add(foto);

    public void Remover(Foto foto) => db.Remove(foto);
}
