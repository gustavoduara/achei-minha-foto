using SkiaSharp;

namespace AcheiMinhaFoto.Infrastructure.Imagens;

/// <summary>Aplica a orientação do EXIF, já que as versões geradas não levam metadados.</summary>
internal static class Orientacao
{
    public static bool TrocaLados(SKEncodedOrigin origem) => origem >= SKEncodedOrigin.LeftTop;

    /// <summary>Matriz que leva os pixels gravados para a posição em que a foto deve ser vista.</summary>
    public static SKMatrix Matriz(SKEncodedOrigin origem, int largura, int altura) => origem switch
    {
        SKEncodedOrigin.TopRight => new SKMatrix(-1, 0, largura, 0, 1, 0, 0, 0, 1),
        SKEncodedOrigin.BottomRight => new SKMatrix(-1, 0, largura, 0, -1, altura, 0, 0, 1),
        SKEncodedOrigin.BottomLeft => new SKMatrix(1, 0, 0, 0, -1, altura, 0, 0, 1),
        SKEncodedOrigin.LeftTop => new SKMatrix(0, 1, 0, 1, 0, 0, 0, 0, 1),
        SKEncodedOrigin.RightTop => new SKMatrix(0, -1, altura, 1, 0, 0, 0, 0, 1),
        SKEncodedOrigin.RightBottom => new SKMatrix(0, -1, altura, -1, 0, largura, 0, 0, 1),
        SKEncodedOrigin.LeftBottom => new SKMatrix(0, 1, 0, -1, 0, largura, 0, 0, 1),
        _ => SKMatrix.Identity,
    };
}
