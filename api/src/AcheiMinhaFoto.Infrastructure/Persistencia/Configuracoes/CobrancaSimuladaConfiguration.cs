using AcheiMinhaFoto.Infrastructure.Pagamentos;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AcheiMinhaFoto.Infrastructure.Persistencia.Configuracoes;

internal sealed class CobrancaSimuladaConfiguration : IEntityTypeConfiguration<CobrancaSimulada>
{
    public void Configure(EntityTypeBuilder<CobrancaSimulada> builder)
    {
        builder.ToTable("cobrancas_simuladas");
        builder.Property(c => c.Valor).HasPrecision(12, 2);
        builder.Property(c => c.Estado).HasConversion<string>().HasMaxLength(20);
        builder.HasIndex(c => c.PedidoId);
    }
}
