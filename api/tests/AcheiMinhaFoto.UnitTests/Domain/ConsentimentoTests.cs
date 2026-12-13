using AcheiMinhaFoto.Domain.Comum;
using AcheiMinhaFoto.Domain.Consentimentos;

namespace AcheiMinhaFoto.UnitTests.Domain;

public class ConsentimentoTests
{
    private static readonly DateTimeOffset Agora = new(2026, 12, 4, 12, 0, 0, TimeSpan.Zero);
    private static readonly string Hash = new('a', 64);

    [Fact]
    public void Registra_ativo_e_pode_ser_revogado()
    {
        var consentimento = ConsentimentoLGPD.Registrar(Guid.NewGuid(), "1.0", "Encontrar fotos", Hash, Agora);
        Assert.True(consentimento.EstaAtivo);

        consentimento.Revogar(Agora.AddDays(1));

        Assert.False(consentimento.EstaAtivo);
        Assert.Equal(Agora.AddDays(1), consentimento.RevogadoEm);
    }

    [Fact]
    public void Revogar_duas_vezes_mantem_a_primeira_data()
    {
        var consentimento = ConsentimentoLGPD.Registrar(Guid.NewGuid(), "1.0", "Encontrar fotos", Hash, Agora);

        consentimento.Revogar(Agora.AddDays(1));
        consentimento.Revogar(Agora.AddDays(5));

        Assert.Equal(Agora.AddDays(1), consentimento.RevogadoEm);
    }

    [Theory]
    [InlineData("", "finalidade")]
    [InlineData("1.0", " ")]
    public void Exige_versao_e_finalidade(string versao, string finalidade)
    {
        Assert.Throws<RegraDeNegocioException>(() => ConsentimentoLGPD.Registrar(Guid.NewGuid(), versao, finalidade, Hash, Agora));
    }

    [Theory]
    [InlineData("")]
    [InlineData("curto")]
    [InlineData("ZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZ")]
    [InlineData("AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA")]
    public void Recusa_hash_que_nao_e_sha256_em_hexadecimal(string hash)
    {
        Assert.Throws<RegraDeNegocioException>(() => ConsentimentoLGPD.Registrar(Guid.NewGuid(), "1.0", "Encontrar fotos", hash, Agora));
    }

    [Fact]
    public void Confere_o_segredo_pelo_hash()
    {
        var consentimento = ConsentimentoLGPD.Registrar(Guid.NewGuid(), "1.0", "Encontrar fotos", Hash, Agora);

        Assert.True(consentimento.ConfereCom(Hash));
        Assert.False(consentimento.ConfereCom(new string('b', 64)));
        Assert.False(consentimento.ConfereCom(""));
        Assert.False(consentimento.ConfereCom("a"));
    }
}
