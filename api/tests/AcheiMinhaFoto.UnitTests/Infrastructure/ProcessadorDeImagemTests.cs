using System.Text;
using AcheiMinhaFoto.Application.Abstracoes;
using AcheiMinhaFoto.Domain.Comum;
using AcheiMinhaFoto.Infrastructure.Imagens;
using AcheiMinhaFoto.UnitTests.Fakes;
using SkiaSharp;

namespace AcheiMinhaFoto.UnitTests.Infrastructure;

public class ProcessadorDeImagemTests
{
    private readonly ProcessadorDeImagem _processador = new();

    private Task<ImagemProcessada> Processar(byte[] original) => _processador.ProcessarAsync(original, CancellationToken.None);

    [Theory]
    [InlineData(SKEncodedImageFormat.Jpeg, "image/jpeg", "jpg")]
    [InlineData(SKEncodedImageFormat.Png, "image/png", "png")]
    [InlineData(SKEncodedImageFormat.Webp, "image/webp", "webp")]
    public async Task Detecta_o_tipo_pelo_conteudo(SKEncodedImageFormat formato, string tipo, string extensao)
    {
        var resultado = await Processar(Imagens.Criar(formato: formato));

        Assert.Equal(tipo, resultado.TipoConteudo);
        Assert.Equal(extensao, resultado.Extensao);
    }

    [Fact]
    public async Task Reduz_mantendo_a_proporcao()
    {
        var resultado = await Processar(Imagens.Criar(3200, 1600));

        using var miniatura = SKBitmap.Decode(resultado.Miniatura);
        using var visualizacao = SKBitmap.Decode(resultado.MarcaDagua);
        Assert.Equal((400, 200), (miniatura.Width, miniatura.Height));
        Assert.Equal((1600, 800), (visualizacao.Width, visualizacao.Height));
    }

    [Fact]
    public async Task Nao_amplia_imagens_pequenas()
    {
        var resultado = await Processar(Imagens.Criar(100, 80));

        using var miniatura = SKBitmap.Decode(resultado.Miniatura);
        Assert.Equal((100, 80), (miniatura.Width, miniatura.Height));
    }

    [Fact]
    public async Task Aplica_a_orientacao_e_remove_os_metadados()
    {
        // orientação 6: a câmera estava de lado e a foto deve girar 90 graus no sentido horário
        var original = Imagens.ComExif(Imagens.Criar(400, 200), orientacao: 6, segredo: "LATITUDE-SECRETA");

        var resultado = await Processar(original);

        using var visualizacao = SKBitmap.Decode(resultado.MarcaDagua);
        Assert.Equal((200, 400), (visualizacao.Width, visualizacao.Height));
        var (topo, base_) = (visualizacao.GetPixel(100, 50), visualizacao.GetPixel(100, 350));
        Assert.True(topo.Red > topo.Blue, "o topo deveria ser vermelho");
        Assert.True(base_.Blue > base_.Red, "a base deveria ser azul");
        foreach (var versao in new[] { resultado.Miniatura, resultado.MarcaDagua })
        {
            var texto = Encoding.ASCII.GetString(versao);
            Assert.DoesNotContain("LATITUDE-SECRETA", texto);
            Assert.DoesNotContain("Exif", texto);
        }
    }

    [Fact]
    public async Task A_marca_dagua_altera_uma_parte_relevante_da_imagem()
    {
        var resultado = await Processar(Imagens.Criar(800, 800));

        using var visualizacao = SKBitmap.Decode(resultado.MarcaDagua);
        // longe da divisa, a metade esquerda seria vermelho puro sem a marca
        var alterados = 0;
        var total = 0;
        for (var x = 0; x < 350; x += 2)
        {
            for (var y = 0; y < 800; y += 2, total++)
            {
                var cor = visualizacao.GetPixel(x, y);
                if (cor.Green > 25 || cor.Red < 225)
                    alterados++;
            }
        }
        Assert.InRange((double)alterados / total, 0.03, 0.6);
    }

    [Fact]
    public Task Recusa_o_que_nao_e_imagem() =>
        Assert.ThrowsAsync<RegraDeNegocioException>(() => Processar("<script>alert(1)</script>"u8.ToArray()));

    [Fact]
    public async Task Recusa_formato_nao_aceito()
    {
        // um gif válido de 1x1
        var gif = Convert.FromBase64String("R0lGODlhAQABAIAAAP///wAAACH5BAEAAAAALAAAAAABAAEAAAICRAEAOw==");

        await Assert.ThrowsAsync<RegraDeNegocioException>(() => Processar(gif));
    }

    [Fact]
    public async Task Recusa_jpeg_cortado()
    {
        var inteiro = Imagens.Criar(1000, 1000);

        await Assert.ThrowsAsync<RegraDeNegocioException>(() => Processar(inteiro[..(inteiro.Length / 2)]));
    }

    [Fact]
    public async Task Recusa_dimensoes_exageradas_sem_abrir_a_imagem()
    {
        // cabeçalho png declarando 30000 x 30000 pixels
        var png = Imagens.Criar(1, 1, SKEncodedImageFormat.Png);
        byte[] lado = [0, 0, 0x75, 0x30];
        lado.CopyTo(png, 16);
        lado.CopyTo(png, 20);
        BitConverter.GetBytes(System.Buffers.Binary.BinaryPrimitives.ReverseEndianness(Crc32(png.AsSpan(12, 17)))).CopyTo(png, 29);

        var erro = await Assert.ThrowsAsync<RegraDeNegocioException>(() => Processar(png));

        Assert.Contains("megapixels", erro.Message);
    }

    private static uint Crc32(ReadOnlySpan<byte> dados)
    {
        var crc = uint.MaxValue;
        foreach (var b in dados)
        {
            crc ^= b;
            for (var i = 0; i < 8; i++)
                crc = (crc & 1) != 0 ? (crc >> 1) ^ 0xEDB88320 : crc >> 1;
        }
        return ~crc;
    }
}
