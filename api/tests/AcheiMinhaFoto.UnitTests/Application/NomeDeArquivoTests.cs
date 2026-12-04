using AcheiMinhaFoto.Application.Fotos;

namespace AcheiMinhaFoto.UnitTests.Application;

public class NomeDeArquivoTests
{
    [Theory]
    [InlineData("foto.jpg", "foto.jpg")]
    [InlineData("../../etc/passwd", "passwd")]
    [InlineData(@"C:\fotos\festa.png", "festa.png")]
    [InlineData("a\r\nb.jpg", "ab.jpg")]
    [InlineData("pasta/", "sem-nome")]
    public void Limpa_o_nome_enviado(string enviado, string esperado) =>
        Assert.Equal(esperado, NomeDeArquivo.Limpar(enviado));

    [Fact]
    public void Corta_nomes_longos_mantendo_a_extensao()
    {
        var nome = NomeDeArquivo.Limpar(new string('a', 400) + ".jpg");

        Assert.Equal(255, nome.Length);
        Assert.EndsWith(".jpg", nome);
    }
}
