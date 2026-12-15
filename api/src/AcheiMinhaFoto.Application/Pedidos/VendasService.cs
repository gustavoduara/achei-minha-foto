using AcheiMinhaFoto.Application.Abstracoes;
using AcheiMinhaFoto.Application.Eventos;

namespace AcheiMinhaFoto.Application.Pedidos;

/// <summary>O relatório do fotógrafo: só pedidos pagos, e do comprador só uma pista do e-mail.</summary>
public class VendasService(IPedidoRepository pedidos)
{
    public const int TamanhoMaximoDaPagina = 100;

    public async Task<VendasResponse> ResumirAsync(int pagina, int tamanho, Solicitante quem, CancellationToken ct)
    {
        var fotografo = quem.EhAdmin ? (Guid?)null : quem.UsuarioId;
        var totais = await pedidos.TotalizarAsync(fotografo, ct);
        var porEvento = await pedidos.TotalizarPorEventoAsync(fotografo, ct);
        var lista = await pedidos.ListarPagosAsync(
            fotografo, Math.Clamp(pagina, 1, 10_000), Math.Clamp(tamanho, 1, TamanhoMaximoDaPagina), ct);

        return new VendasResponse(
            new TotaisDeVendasResponse(totais.Pedidos, totais.Fotos, totais.Receita),
            [.. porEvento.Select(e => new VendasDoEventoResponse(e.EventoId, e.EventoNome, e.Pedidos, e.Fotos, e.Receita))],
            new Pagina<VendaResponse>(
                [.. lista.Itens.Select(v => new VendaResponse(
                    v.PedidoId, v.EventoNome, v.PagoEm, v.Fotos, v.Total, MascararEmail(v.EmailComprador)))],
                lista.Numero, lista.Tamanho, lista.Total));
    }

    /// <summary>"ana@exemplo.com" vira "a***@exemplo.com": dá para o fotógrafo reconhecer, não para coletar.</summary>
    public static string MascararEmail(string email)
    {
        var arroba = email.IndexOf('@');
        return arroba <= 0 ? "***" : $"{email[0]}***{email[arroba..]}";
    }
}
