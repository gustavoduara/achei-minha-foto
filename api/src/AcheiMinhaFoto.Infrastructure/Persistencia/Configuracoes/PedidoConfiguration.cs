using AcheiMinhaFoto.Domain.Eventos;
using AcheiMinhaFoto.Domain.Pedidos;
using AcheiMinhaFoto.Domain.Usuarios;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AcheiMinhaFoto.Infrastructure.Persistencia.Configuracoes;

internal sealed class PedidoConfiguration : IEntityTypeConfiguration<Pedido>
{
    public void Configure(EntityTypeBuilder<Pedido> builder)
    {
        builder.ToTable("pedidos");
        builder.Property(p => p.EmailComprador).HasMaxLength(Usuario.TamanhoMaximoEmail);
        builder.Property(p => p.Total).HasPrecision(12, 2);
        builder.Property(p => p.Status).HasConversion<string>().HasMaxLength(30);
        builder.HasIndex(p => p.EventoId);
        builder.HasOne<Evento>().WithMany().HasForeignKey(p => p.EventoId).OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(p => p.Itens).WithOne().HasForeignKey(i => i.PedidoId).OnDelete(DeleteBehavior.Cascade);
    }
}
