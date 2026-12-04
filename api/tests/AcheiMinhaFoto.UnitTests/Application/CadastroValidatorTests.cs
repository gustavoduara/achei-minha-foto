using AcheiMinhaFoto.Application.Autenticacao;
using AcheiMinhaFoto.Domain.Usuarios;

namespace AcheiMinhaFoto.UnitTests.Application;

public class CadastroValidatorTests
{
    private static readonly CadastroRequest Valido = new("Ana", "ana@exemplo.com", "senha-bem-longa", Perfil.Fotografo);
    private readonly CadastroValidator _validador = new();

    [Fact]
    public void Aceita_um_cadastro_correto() => Assert.True(_validador.Validate(Valido).IsValid);

    [Fact]
    public void Recusa_o_cadastro_de_administrador() =>
        Assert.False(_validador.Validate(Valido with { Perfil = Perfil.Admin }).IsValid);

    [Theory]
    [InlineData("curta")]
    [InlineData("")]
    public void Recusa_senha_fraca(string senha) =>
        Assert.False(_validador.Validate(Valido with { Senha = senha }).IsValid);

    [Fact]
    public void Recusa_email_mal_formado() =>
        Assert.False(_validador.Validate(Valido with { Email = "ana" }).IsValid);
}
