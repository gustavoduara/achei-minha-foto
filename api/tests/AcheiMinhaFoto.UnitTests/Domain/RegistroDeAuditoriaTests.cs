using AcheiMinhaFoto.Domain.Auditoria;
using AcheiMinhaFoto.Domain.Comum;

namespace AcheiMinhaFoto.UnitTests.Domain;

public class RegistroDeAuditoriaTests
{
    private static readonly DateTimeOffset Agora = new(2026, 12, 11, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Registra_o_fato_sem_dado_pessoal()
    {
        var eventoId = Guid.NewGuid();

        var registro = RegistroDeAuditoria.Registrar(TipoDeAuditoria.BiometriaDoEventoExcluida, eventoId, null, 42, Agora);

        Assert.Equal(TipoDeAuditoria.BiometriaDoEventoExcluida, registro.Tipo);
        Assert.Equal(eventoId, registro.EventoId);
        Assert.Equal(42, registro.Quantidade);
        Assert.Equal(Agora, registro.CriadoEm);
    }

    [Fact]
    public void Recusa_quantidade_negativa()
    {
        Assert.Throws<RegraDeNegocioException>(() =>
            RegistroDeAuditoria.Registrar(TipoDeAuditoria.ConsentimentoRevogado, Guid.NewGuid(), Guid.NewGuid(), -1, Agora));
    }
}
