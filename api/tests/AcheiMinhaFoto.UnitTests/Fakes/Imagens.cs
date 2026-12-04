using SkiaSharp;

namespace AcheiMinhaFoto.UnitTests.Fakes;

/// <summary>Imagens geradas em código; o projeto não versiona fotos.</summary>
internal static class Imagens
{
    /// <summary>Metade esquerda vermelha e metade direita azul.</summary>
    public static byte[] Criar(int largura = 400, int altura = 200, SKEncodedImageFormat formato = SKEncodedImageFormat.Jpeg)
    {
        using var superficie = SKSurface.Create(new SKImageInfo(largura, altura));
        superficie.Canvas.Clear(SKColors.Red);
        using var azul = new SKPaint { Color = SKColors.Blue };
        superficie.Canvas.DrawRect(largura / 2f, 0, largura / 2f, altura, azul);
        using var imagem = superficie.Snapshot();
        using var dados = imagem.Encode(formato, 95);
        return dados.ToArray();
    }

    /// <summary>Insere um bloco EXIF com a orientação e um texto que simula a localização.</summary>
    public static byte[] ComExif(byte[] jpeg, byte orientacao, string segredo)
    {
        byte[] tiff =
        [
            (byte)'E', (byte)'x', (byte)'i', (byte)'f', 0, 0,
            (byte)'I', (byte)'I', 42, 0, 8, 0, 0, 0, // cabeçalho tiff
            1, 0, // uma entrada
            0x12, 0x01, 3, 0, 1, 0, 0, 0, orientacao, 0, 0, 0, // tag de orientação
            0, 0, 0, 0,
        ];
        byte[] conteudo = [.. tiff, .. System.Text.Encoding.ASCII.GetBytes(segredo)];
        var tamanho = conteudo.Length + 2;

        // o segmento APP1 vem logo depois do marcador de início do jpeg
        return [.. jpeg[..2], 0xFF, 0xE1, (byte)(tamanho >> 8), (byte)tamanho, .. conteudo, .. jpeg[2..]];
    }
}
