using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using AcheiMinhaFoto.Application.Pagamentos;
using AcheiMinhaFoto.Infrastructure.Persistencia;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace AcheiMinhaFoto.Infrastructure.Pagamentos;

/// <summary>
/// O provedor de mentira (ADR 9): roda sem conta e no CI, mas segue o caminho do real. A cobrança mora no
/// banco, "pagar" gera um webhook assinado com HMAC e quem confirma o pedido é a consulta, nunca o corpo.
/// </summary>
internal sealed class GatewaySimulado(AppDbContext db, IOptions<PagamentoOptions> opcoes, TimeProvider relogio) : IGatewayDePagamento
{
    public const string NomeDoProvedor = "simulado";
    public const string CabecalhoDaAssinatura = "X-Assinatura";
    private const string Prefixo = "sim_";

    public string Nome => NomeDoProvedor;

    public async Task<CobrancaCriada> CriarCobrancaPixAsync(NovaCobranca cobranca, CancellationToken ct)
    {
        var simulada = CobrancaSimulada.Criar(cobranca.PedidoId, cobranca.Valor, relogio.GetUtcNow());
        db.Add(simulada);
        await db.SaveChangesAsync(ct);
        // não é um Pix válido de propósito: nenhum banco consegue pagar isto
        return new CobrancaCriada($"{Prefixo}{simulada.Id:N}", $"PIX-SIMULADO-{simulada.Id:N}");
    }

    public async Task<SituacaoDaCobranca?> ConsultarAsync(string idNoProvedor, CancellationToken ct)
    {
        var simulada = await ObterAsync(idNoProvedor, ct);
        return simulada is null ? null : new SituacaoDaCobranca(simulada.Estado, simulada.Valor);
    }

    public ResultadoDaNotificacao LerNotificacao(NotificacaoRecebida notificacao)
    {
        var assinatura = notificacao.Cabecalhos.GetValueOrDefault(CabecalhoDaAssinatura);
        if (assinatura is null || !assinatura.StartsWith("sha256=", StringComparison.Ordinal)
            || !CryptographicOperations.FixedTimeEquals(
                Encoding.ASCII.GetBytes(assinatura["sha256=".Length..].ToLowerInvariant()),
                Encoding.ASCII.GetBytes(Assinar(notificacao.Corpo))))
        {
            return new ResultadoDaNotificacao(false, null);
        }

        try
        {
            using var json = JsonDocument.Parse(notificacao.Corpo);
            var raiz = json.RootElement;
            var tipo = raiz.TryGetProperty("tipo", out var t) ? t.GetString() : null;
            var id = raiz.TryGetProperty("id", out var i) ? i.GetString() : null;
            return new ResultadoDaNotificacao(true, tipo == "pagamento" ? id : null);
        }
        catch (JsonException)
        {
            return new ResultadoDaNotificacao(true, null);
        }
    }

    internal async Task<CobrancaSimulada?> ObterAsync(string idNoProvedor, CancellationToken ct) =>
        idNoProvedor.StartsWith(Prefixo, StringComparison.Ordinal)
        && Guid.TryParseExact(idNoProvedor[Prefixo.Length..], "N", out var id)
            ? await db.Set<CobrancaSimulada>().FirstOrDefaultAsync(c => c.Id == id, ct)
            : null;

    internal string Assinar(string corpo) =>
        Convert.ToHexStringLower(HMACSHA256.HashData(Encoding.UTF8.GetBytes(opcoes.Value.SegredoDoWebhook), Encoding.UTF8.GetBytes(corpo)));
}

/// <summary>Quem "paga" o Pix do provedor simulado. Só está disponível quando ele é o provedor em uso.</summary>
internal sealed class SimuladorDePagamento(IOptions<PagamentoOptions> opcoes, IServiceProvider servicos) : ISimuladorDePagamento
{
    public bool Disponivel => opcoes.Value.Provedor == ProvedorDePagamento.Simulado;

    public async Task<NotificacaoRecebida> AprovarAsync(string idNoProvedor, CancellationToken ct)
    {
        if (!Disponivel)
            throw new InvalidOperationException("O provedor simulado não está em uso.");

        var gateway = (GatewaySimulado)servicos.GetService(typeof(GatewaySimulado))!;
        var simulada = await gateway.ObterAsync(idNoProvedor, ct)
            ?? throw new InvalidOperationException("Cobrança simulada não encontrada.");
        simulada.Aprovar();
        await ((AppDbContext)servicos.GetService(typeof(AppDbContext))!).SaveChangesAsync(ct);

        var corpo = JsonSerializer.Serialize(new { tipo = "pagamento", id = idNoProvedor });
        return new NotificacaoRecebida(
            corpo,
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                [GatewaySimulado.CabecalhoDaAssinatura] = $"sha256={gateway.Assinar(corpo)}",
            },
            new Dictionary<string, string>());
    }
}
