using AcheiMinhaFoto.Infrastructure.Imagens;
using SkiaSharp;

namespace AcheiMinhaFoto.UnitTests.Infrastructure;

public class OrientacaoTests
{
    // o ponto (10, 20) de uma imagem gravada com 300 x 200 e onde ele aparece na foto em pé
    [Theory]
    [InlineData(SKEncodedOrigin.TopLeft, false, 10, 20)]
    [InlineData(SKEncodedOrigin.TopRight, false, 290, 20)]
    [InlineData(SKEncodedOrigin.BottomRight, false, 290, 180)]
    [InlineData(SKEncodedOrigin.BottomLeft, false, 10, 180)]
    [InlineData(SKEncodedOrigin.LeftTop, true, 20, 10)]
    [InlineData(SKEncodedOrigin.RightTop, true, 180, 10)]
    [InlineData(SKEncodedOrigin.RightBottom, true, 180, 290)]
    [InlineData(SKEncodedOrigin.LeftBottom, true, 20, 290)]
    public void Leva_cada_orientacao_do_exif_para_a_posicao_certa(SKEncodedOrigin origem, bool trocaLados, float x, float y)
    {
        var ponto = Orientacao.Matriz(origem, 300, 200).MapPoint(10, 20);

        Assert.Equal((x, y), (ponto.X, ponto.Y));
        Assert.Equal(trocaLados, Orientacao.TrocaLados(origem));
    }
}
