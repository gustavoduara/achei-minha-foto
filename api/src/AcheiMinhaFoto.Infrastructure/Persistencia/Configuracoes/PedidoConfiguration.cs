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
        // xmin do PostgreSQL: quem confirmar e quem cancelar ao mesmo tempo não se sobrescrevem
        builder.Property<uint>("Versao").IsRowVersion();
        builder.Property(p => p.EmailComprador).HasMaxLength(Usuario.TamanhoMaximoEmail);
        builder.Property(p => p.Total).HasPrecision(12, 2);
        builder.Property(p => p.Status).HasConversion<string>().HasMaxLength(30);
        builder.Property(p => p.SegredoHash).HasColumnType("char(64)");
        builder.Property(p => p.Provedor).HasMaxLength(30);
        builder.Property(p => p.CobrancaId).HasMaxLength(100);
        builder.Property(p => p.PixCopiaECola).HasMaxLength(1000);
        builder.HasIndex(p => p.EventoId);
        // o webhook acha o pedido pela cobrança; o índice também impede duas cobranças iguais
        builder.HasIndex(p => new { p.Provedor, p.CobrancaId }).IsUnique();
        builder.HasIndex(p => new { p.Status, p.PagoEm });
        builder.HasOne<Evento>().WithMany().HasForeignKey(p => p.EventoId).OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(p => p.Itens).WithOne().HasForeignKey(i => i.PedidoId).OnDelete(DeleteBehavior.Cascade);
    }
}
