using AcheiMinhaFoto.Domain.Usuarios;

namespace AcheiMinhaFoto.UnitTests.Domain;

public class RefreshTokenTests
{
    private static readonly DateTimeOffset Agora = new(2026, 12, 4, 12, 0, 0, TimeSpan.Zero);

    private static RefreshToken Novo() => RefreshToken.Criar(Guid.NewGuid(), "hash", Agora, TimeSpan.FromDays(7));

    [Fact]
    public void Fica_ativo_ate_expirar()
    {
        var token = Novo();

        Assert.True(token.EstaAtivo(Agora.AddDays(6)));
        Assert.False(token.EstaAtivo(Agora.AddDays(7)));
    }

    [Fact]
    public void Revogar_desativa_e_preserva_a_primeira_data()
    {
        var token = Novo();

        token.Revogar(Agora.AddHours(1));
        token.Revogar(Agora.AddHours(2));

        Assert.False(token.EstaAtivo(Agora.AddHours(1)));
        Assert.Equal(Agora.AddHours(1), token.RevogadoEm);
    }
}
