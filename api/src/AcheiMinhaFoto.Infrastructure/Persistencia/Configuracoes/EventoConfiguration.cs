using AcheiMinhaFoto.Domain.Eventos;
using AcheiMinhaFoto.Domain.Usuarios;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AcheiMinhaFoto.Infrastructure.Persistencia.Configuracoes;

internal sealed class EventoConfiguration : IEntityTypeConfiguration<Evento>
{
    public void Configure(EntityTypeBuilder<Evento> builder)
    {
        builder.ToTable("eventos");
        builder.Property(e => e.Nome).HasMaxLength(Evento.TamanhoMaximoNome);
        builder.Property(e => e.Descricao).HasMaxLength(Evento.TamanhoMaximoDescricao);
        builder.Property(e => e.Local).HasMaxLength(Evento.TamanhoMaximoLocal);
        builder.Property(e => e.PrecoPorFoto).HasPrecision(10, 2);
        builder.Property(e => e.CodigoAcesso).HasMaxLength(CodigoAcesso.Tamanho);
        builder.Property(e => e.Status).HasConversion<string>().HasMaxLength(20);
        builder.Ignore(e => e.ExcluirBiometriaEm);
        builder.HasIndex(e => e.CodigoAcesso).IsUnique();
        builder.HasIndex(e => new { e.FotografoId, e.Data });
        builder.HasOne<Usuario>().WithMany().HasForeignKey(e => e.FotografoId).OnDelete(DeleteBehavior.Restrict);
    }
}
