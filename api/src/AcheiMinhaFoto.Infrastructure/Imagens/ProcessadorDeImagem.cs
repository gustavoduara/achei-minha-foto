using AcheiMinhaFoto.Application.Abstracoes;
using AcheiMinhaFoto.Domain.Comum;
using SkiaSharp;

namespace AcheiMinhaFoto.Infrastructure.Imagens;

public sealed class ProcessadorDeImagem : IProcessadorDeImagem
{
    public const int LadoDaMiniatura = 400;
    public const int LadoDaVisualizacao = 1600;
    public const long MaximoDePixels = 50_000_000;

    // abrir uma foto grande custa centenas de megabytes, então poucas são abertas por vez
    private readonly SemaphoreSlim _vagas = new(2);

    public async Task<ImagemProcessada> ProcessarAsync(byte[] original, CancellationToken ct)
    {
        await _vagas.WaitAsync(ct);
        try
        {
            return Processar(original);
        }
        finally
        {
            _vagas.Release();
        }
    }

    private static ImagemProcessada Processar(byte[] original)
    {
        using var dados = SKData.CreateCopy(original);
        using var codec = SKCodec.Create(dados) ?? throw Invalida();
        var (tipo, extensao) = codec.EncodedFormat switch
        {
            SKEncodedImageFormat.Jpeg => ("image/jpeg", "jpg"),
            SKEncodedImageFormat.Png => ("image/png", "png"),
            SKEncodedImageFormat.Webp => ("image/webp", "webp"),
            _ => throw Invalida(),
        };

        // as dimensões vêm do cabeçalho: um arquivo pequeno pode exigir gigabytes ao abrir
        var (largura, altura) = (codec.Info.Width, codec.Info.Height);
        if ((long)largura * altura > MaximoDePixels)
            throw new RegraDeNegocioException($"A imagem passa de {MaximoDePixels / 1_000_000} megapixels.");

        // converte para sRGB, para fotos em outros perfis de cor não ficarem lavadas
        using var espacoDeCor = SKColorSpace.CreateSrgb();
        var formato = new SKImageInfo(largura, altura, SKColorType.Rgba8888, SKAlphaType.Premul, espacoDeCor);
        using var bitmap = new SKBitmap(formato);
        if (codec.GetPixels(formato, bitmap.GetPixels()) != SKCodecResult.Success)
            throw Invalida();
        using var imagem = SKImage.FromBitmap(bitmap);

        return new ImagemProcessada(
            tipo,
            extensao,
            Gerar(imagem, codec.EncodedOrigin, LadoDaMiniatura, qualidade: 75),
            Gerar(imagem, codec.EncodedOrigin, LadoDaVisualizacao, qualidade: 80));
    }

    private static byte[] Gerar(SKImage imagem, SKEncodedOrigin origem, int ladoMaximo, int qualidade)
    {
        var (largura, altura) = Orientacao.TrocaLados(origem)
            ? (imagem.Height, imagem.Width)
            : (imagem.Width, imagem.Height);
        var escala = Math.Min(1f, (float)ladoMaximo / Math.Max(largura, altura));
        var (larguraFinal, alturaFinal) = (Math.Max(1, (int)Math.Round(largura * escala)), Math.Max(1, (int)Math.Round(altura * escala)));

        using var superficie = SKSurface.Create(new SKImageInfo(larguraFinal, alturaFinal))
            ?? throw new InvalidOperationException("Não foi possível criar a superfície de desenho.");
        var canvas = superficie.Canvas;
        canvas.Clear(SKColors.White); // fundo para imagens com transparência

        canvas.Save();
        canvas.Scale(escala);
        var matriz = Orientacao.Matriz(origem, imagem.Width, imagem.Height);
        canvas.Concat(in matriz);
        canvas.DrawImage(imagem, 0, 0, new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear));
        canvas.Restore();

        MarcaDagua.Desenhar(canvas, larguraFinal, alturaFinal);

        using var resultado = superficie.Snapshot();
        using var jpeg = resultado.Encode(SKEncodedImageFormat.Jpeg, qualidade);
        return jpeg.ToArray();
    }

    private static RegraDeNegocioException Invalida() =>
        new("O arquivo não é uma imagem JPEG, PNG ou WebP válida.");
}
