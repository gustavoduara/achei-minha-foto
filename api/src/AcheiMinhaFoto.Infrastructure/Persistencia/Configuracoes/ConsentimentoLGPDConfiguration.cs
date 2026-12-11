using AcheiMinhaFoto.Domain.Consentimentos;
using AcheiMinhaFoto.Domain.Eventos;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AcheiMinhaFoto.Infrastructure.Persistencia.Configuracoes;

internal sealed class ConsentimentoLGPDConfiguration : IEntityTypeConfiguration<ConsentimentoLGPD>
{
    public void Configure(EntityTypeBuilder<ConsentimentoLGPD> builder)
    {
        builder.ToTable("consentimentos_lgpd");
        builder.Property(c => c.VersaoTermo).HasMaxLength(ConsentimentoLGPD.TamanhoMaximoVersao);
        builder.Property(c => c.Finalidade).HasMaxLength(ConsentimentoLGPD.TamanhoMaximoFinalidade);
        builder.Property(c => c.SegredoHash).HasMaxLength(ConsentimentoLGPD.TamanhoDoHash).IsFixedLength();
        builder.Ignore(c => c.EstaAtivo);
        builder.HasIndex(c => c.EventoId);
        builder.HasOne<Evento>().WithMany().HasForeignKey(c => c.EventoId).OnDelete(DeleteBehavior.Cascade);
    }
}
