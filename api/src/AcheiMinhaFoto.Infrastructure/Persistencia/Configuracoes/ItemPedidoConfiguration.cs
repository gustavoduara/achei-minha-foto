using AcheiMinhaFoto.Domain.Fotos;
using AcheiMinhaFoto.Domain.Pedidos;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AcheiMinhaFoto.Infrastructure.Persistencia.Configuracoes;

internal sealed class ItemPedidoConfiguration : IEntityTypeConfiguration<ItemPedido>
{
    public void Configure(EntityTypeBuilder<ItemPedido> builder)
    {
        builder.ToTable("itens_pedido");
        builder.Property(i => i.Preco).HasPrecision(10, 2);
        builder.HasIndex(i => new { i.PedidoId, i.FotoId }).IsUnique();
        builder.HasOne<Foto>().WithMany().HasForeignKey(i => i.FotoId).OnDelete(DeleteBehavior.Restrict);
    }
}
