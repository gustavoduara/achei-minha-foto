using AcheiMinhaFoto.Domain.Auditoria;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AcheiMinhaFoto.Infrastructure.Persistencia.Configuracoes;

internal sealed class RegistroDeAuditoriaConfiguration : IEntityTypeConfiguration<RegistroDeAuditoria>
{
    public void Configure(EntityTypeBuilder<RegistroDeAuditoria> builder)
    {
        builder.ToTable("auditoria_lgpd");
        builder.Property(r => r.Tipo).HasConversion<string>().HasMaxLength(40);
        // sem chave estrangeira de propósito: a prova de que o dado foi apagado deve sobreviver ao evento
        builder.HasIndex(r => new { r.EventoId, r.CriadoEm });
    }
}
