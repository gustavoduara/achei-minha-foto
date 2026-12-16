using AcheiMinhaFoto.Application.Pagamentos;
using AcheiMinhaFoto.Domain.Comum;

namespace AcheiMinhaFoto.Infrastructure.Pagamentos;

/// <summary>
/// A "conta" do provedor simulado. Mora no banco, e não em memória, para uma cobrança sobreviver a
/// um reinício da API, como aconteceria num provedor de verdade.
/// </summary>
internal class CobrancaSimulada : Entidade
{
    public Guid PedidoId { get; private set; }
    public decimal Valor { get; private set; }
    public EstadoDaCobranca Estado { get; private set; }

    private CobrancaSimulada() { }

    public static CobrancaSimulada Criar(Guid pedidoId, decimal valor, DateTimeOffset agora) => new()
    {
        PedidoId = pedidoId,
        Valor = valor,
        Estado = EstadoDaCobranca.Pendente,
        CriadoEm = agora,
    };

    public void Aprovar() => Estado = EstadoDaCobranca.Aprovada;
}
