using AcheiMinhaFoto.Application.Abstracoes;
using AcheiMinhaFoto.Domain.Eventos;
using Microsoft.EntityFrameworkCore;

namespace AcheiMinhaFoto.Infrastructure.Persistencia.Repositorios;

internal sealed class EventoRepository(AppDbContext db) : IEventoRepository
{
    public Task<Evento?> ObterPorIdAsync(Guid id, CancellationToken ct) =>
        db.Set<Evento>().FirstOrDefaultAsync(e => e.Id == id, ct);

    public Task<Evento?> ObterPorCodigoAsync(string codigoAcesso, CancellationToken ct) =>
        db.Set<Evento>().FirstOrDefaultAsync(e => e.CodigoAcesso == codigoAcesso, ct);

    public async Task<IReadOnlyList<Evento>> ListarComBiometriaVencidaAsync(DateOnly hoje, int limite, CancellationToken ct) =>
        await db.Set<Evento>()
            .Where(e => e.BiometriaExcluidaEm == null
                     && (e.Status == StatusEvento.Encerrado || e.Data.AddDays(e.DiasRetencao) <= hoje))
            .OrderBy(e => e.Data)
            .Take(limite)
            .ToListAsync(ct);

    public async Task<Pagina<Evento>> ListarAsync(Guid? fotografoId, int numero, int tamanho, CancellationToken ct)
    {
        var consulta = db.Set<Evento>().AsNoTracking();
        if (fotografoId is not null)
            consulta = consulta.Where(e => e.FotografoId == fotografoId);

        var total = await consulta.CountAsync(ct);
        var itens = await consulta
            .OrderByDescending(e => e.Data).ThenByDescending(e => e.Id)
            .Skip((numero - 1) * tamanho)
            .Take(tamanho)
            .ToListAsync(ct);

        return new Pagina<Evento>(itens, numero, tamanho, total);
    }

    public void Adicionar(Evento evento) => db.Add(evento);

    public void Remover(Evento evento) => db.Remove(evento);
}
