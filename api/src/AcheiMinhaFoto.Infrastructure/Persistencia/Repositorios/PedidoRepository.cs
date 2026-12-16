using AcheiMinhaFoto.Application.Abstracoes;
using AcheiMinhaFoto.Domain.Eventos;
using AcheiMinhaFoto.Domain.Pedidos;
using Microsoft.EntityFrameworkCore;

namespace AcheiMinhaFoto.Infrastructure.Persistencia.Repositorios;

internal sealed class PedidoRepository(AppDbContext db) : IPedidoRepository
{
    public Task<Pedido?> ObterPorIdAsync(Guid id, CancellationToken ct) =>
        db.Set<Pedido>().Include(p => p.Itens).FirstOrDefaultAsync(p => p.Id == id, ct);

    public Task<Pedido?> ObterPorCobrancaAsync(string provedor, string cobrancaId, CancellationToken ct) =>
        db.Set<Pedido>().Include(p => p.Itens).FirstOrDefaultAsync(p => p.Provedor == provedor && p.CobrancaId == cobrancaId, ct);

    public void Adicionar(Pedido pedido) => db.Add(pedido);

    public async Task<IReadOnlyList<Pedido>> ListarAguardandoVencidosAsync(DateTimeOffset antesDe, int limite, CancellationToken ct) =>
        await db.Set<Pedido>().Include(p => p.Itens)
            .Where(p => p.Status == StatusPedido.AguardandoPagamento && p.ExpiraEm < antesDe)
            .OrderBy(p => p.ExpiraEm)
            .Take(limite)
            .ToListAsync(ct);

    public async Task<TotaisDeVendas> TotalizarAsync(Guid? fotografoId, CancellationToken ct)
    {
        var pagos = Pagos(fotografoId);
        var pedidos = await pagos.CountAsync(ct);
        var fotos = await pagos.SelectMany(p => p.Itens).CountAsync(ct);
        var receita = await pagos.SumAsync(p => (decimal?)p.Total, ct) ?? 0m;
        return new TotaisDeVendas(pedidos, fotos, receita);
    }

    public async Task<IReadOnlyList<VendasDoEvento>> TotalizarPorEventoAsync(Guid? fotografoId, CancellationToken ct) =>
        await (from p in Pagos(fotografoId)
               join e in db.Set<Evento>().AsNoTracking() on p.EventoId equals e.Id
               group p by new { e.Id, e.Nome } into g
               orderby g.Sum(p => p.Total) descending
               select new VendasDoEvento(g.Key.Id, g.Key.Nome, g.Count(), g.Sum(p => p.Itens.Count), g.Sum(p => p.Total)))
            .ToListAsync(ct);

    public async Task<Pagina<VendaListada>> ListarPagosAsync(Guid? fotografoId, int numero, int tamanho, CancellationToken ct)
    {
        var consulta = from p in Pagos(fotografoId)
                       join e in db.Set<Evento>().AsNoTracking() on p.EventoId equals e.Id
                       select new { Pedido = p, EventoNome = e.Nome };

        var total = await consulta.CountAsync(ct);
        var itens = await consulta
            .OrderByDescending(x => x.Pedido.PagoEm).ThenByDescending(x => x.Pedido.Id)
            .Skip((numero - 1) * tamanho).Take(tamanho)
            .Select(x => new VendaListada(
                x.Pedido.Id, x.Pedido.EventoId, x.EventoNome, x.Pedido.PagoEm!.Value,
                x.Pedido.Itens.Count, x.Pedido.Total, x.Pedido.EmailComprador))
            .ToListAsync(ct);
        return new Pagina<VendaListada>(itens, numero, tamanho, total);
    }

    private IQueryable<Pedido> Pagos(Guid? fotografoId) =>
        db.Set<Pedido>().AsNoTracking().Where(p =>
            p.Status == StatusPedido.Pago
            && (fotografoId == null || db.Set<Evento>().Any(e => e.Id == p.EventoId && e.FotografoId == fotografoId)));
}
