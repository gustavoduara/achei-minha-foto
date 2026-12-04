using AcheiMinhaFoto.Domain.Comum;
using AcheiMinhaFoto.Domain.Usuarios;

namespace AcheiMinhaFoto.UnitTests.Domain;

public class UsuarioTests
{
    private static readonly DateTimeOffset Agora = new(2026, 12, 4, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Criar_normaliza_o_email_e_apara_o_nome()
    {
        var usuario = Usuario.Criar("  Ana Souza  ", "  Ana@Exemplo.COM ", "hash", Perfil.Fotografo, Agora);

        Assert.Equal("Ana Souza", usuario.Nome);
        Assert.Equal("ana@exemplo.com", usuario.Email);
        Assert.Equal(Agora, usuario.CriadoEm);
    }

    [Theory]
    [InlineData("", "a@b.com", "hash")]
    [InlineData("Ana", " ", "hash")]
    [InlineData("Ana", "a@b.com", "")]
    public void Criar_exige_os_campos_obrigatorios(string nome, string email, string hash)
    {
        Assert.Throws<RegraDeNegocioException>(() => Usuario.Criar(nome, email, hash, Perfil.Convidado, Agora));
    }

    [Fact]
    public void Criar_recusa_perfil_inexistente()
    {
        Assert.Throws<RegraDeNegocioException>(() => Usuario.Criar("Ana", "a@b.com", "hash", (Perfil)99, Agora));
    }
}
