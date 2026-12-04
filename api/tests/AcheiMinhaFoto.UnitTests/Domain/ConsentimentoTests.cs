using AcheiMinhaFoto.Domain.Comum;
using AcheiMinhaFoto.Domain.Consentimentos;

namespace AcheiMinhaFoto.UnitTests.Domain;

public class ConsentimentoTests
{
    private static readonly DateTimeOffset Agora = new(2026, 12, 4, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Registra_ativo_e_pode_ser_revogado()
    {
        var consentimento = ConsentimentoLGPD.Registrar(Guid.NewGuid(), "1.0", "Encontrar fotos", Agora);
        Assert.True(consentimento.EstaAtivo);

        consentimento.Revogar(Agora.AddDays(1));

        Assert.False(consentimento.EstaAtivo);
        Assert.Equal(Agora.AddDays(1), consentimento.RevogadoEm);
    }

    [Theory]
    [InlineData("", "finalidade")]
    [InlineData("1.0", " ")]
    public void Exige_versao_e_finalidade(string versao, string finalidade)
    {
        Assert.Throws<RegraDeNegocioException>(() => ConsentimentoLGPD.Registrar(Guid.NewGuid(), versao, finalidade, Agora));
    }
}
