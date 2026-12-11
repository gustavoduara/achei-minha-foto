using AcheiMinhaFoto.Application.Lgpd;

namespace AcheiMinhaFoto.UnitTests.Application;

public class ComprovanteTests
{
    [Fact]
    public void Monta_e_le_o_mesmo_comprovante_e_so_o_hash_do_segredo_aparece()
    {
        var id = Guid.NewGuid();
        var (segredo, hash) = Comprovante.NovoSegredo();

        var texto = Comprovante.Montar(id, segredo);

        Assert.True(Comprovante.TentarLer(texto, out var idLido, out var hashLido));
        Assert.Equal(id, idLido);
        Assert.Equal(hash, hashLido);
        Assert.Equal(64, hash.Length);
        Assert.DoesNotContain(segredo, hash);
    }

    [Fact]
    public void Cada_segredo_e_diferente_e_tem_43_caracteres_seguros_para_url()
    {
        var (a, _) = Comprovante.NovoSegredo();
        var (b, _) = Comprovante.NovoSegredo();

        Assert.NotEqual(a, b);
        Assert.Equal(43, a.Length);
        Assert.DoesNotContain('+', a);
        Assert.DoesNotContain('/', a);
        Assert.DoesNotContain('=', a);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("sem-ponto")]
    [InlineData("a.b.c")]
    [InlineData("naoehguid00000000000000000000000.AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA")]
    public void Recusa_o_que_nao_tem_o_formato(string? texto)
    {
        Assert.False(Comprovante.TentarLer(texto, out _, out _));
    }

    [Fact]
    public void Recusa_texto_enorme_sem_processar()
    {
        Assert.False(Comprovante.TentarLer(new string('a', 5000), out _, out _));
    }
}
