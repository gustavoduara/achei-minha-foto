using AcheiMinhaFoto.Domain.Eventos;
using AcheiMinhaFoto.Domain.Fotos;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AcheiMinhaFoto.Infrastructure.Persistencia.Configuracoes;

internal sealed class FotoConfiguration : IEntityTypeConfiguration<Foto>
{
    public void Configure(EntityTypeBuilder<Foto> builder)
    {
        builder.ToTable("fotos");
        builder.Property(f => f.NomeOriginal).HasMaxLength(Foto.TamanhoMaximoNomeOriginal);
        builder.Property(f => f.ChaveOriginal).HasMaxLength(300);
        builder.Property(f => f.ChaveMiniatura).HasMaxLength(300);
        builder.Property(f => f.ChaveMarcaDagua).HasMaxLength(300);
        builder.Property(f => f.TipoConteudo).HasMaxLength(100);
        builder.Property(f => f.Status).HasConversion<string>().HasMaxLength(20);
        builder.Property(f => f.MotivoDaFalha).HasMaxLength(Foto.TamanhoMaximoMotivoDaFalha);
        builder.HasIndex(f => new { f.EventoId, f.Status });
        // a varredura de recuperação procura por estado e antiguidade
        builder.HasIndex(f => new { f.Status, f.StatusAlteradoEm });
        builder.HasOne<Evento>().WithMany().HasForeignKey(f => f.EventoId).OnDelete(DeleteBehavior.Cascade);
    }
}
