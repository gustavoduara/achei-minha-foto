using AcheiMinhaFoto.Application.Abstracoes;
using AcheiMinhaFoto.Domain.Fotos;
using AcheiMinhaFoto.Domain.Pedidos;
using Microsoft.EntityFrameworkCore;

namespace AcheiMinhaFoto.Infrastructure.Persistencia.Repositorios;

internal sealed class FotoRepository(AppDbContext db) : IFotoRepository
{
    public Task<Foto?> ObterAsync(Guid eventoId, Guid fotoId, CancellationToken ct) =>
        db.Set<Foto>().FirstOrDefaultAsync(f => f.Id == fotoId && f.EventoId == eventoId, ct);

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

    public Task<bool> EstaEmPedidoAsync(Guid fotoId, CancellationToken ct) =>
        db.Set<ItemPedido>().AnyAsync(i => i.FotoId == fotoId, ct);

    public void Adicionar(Foto foto) => db.Add(foto);

    public void Remover(Foto foto) => db.Remove(foto);
}
