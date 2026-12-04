using SkiaSharp;

namespace AcheiMinhaFoto.Infrastructure.Imagens;

/// <summary>Repete o nome da plataforma em diagonal sobre toda a imagem.</summary>
internal static class MarcaDagua
{
    private const string Texto = "ACHEI MINHA FOTO";

    public static void Desenhar(SKCanvas canvas, int largura, int altura)
    {
        using var tipo = SKFontManager.Default.MatchCharacter('A') ?? SKTypeface.Default;
        using var fonte = new SKFont(tipo, Math.Max(10, Math.Max(largura, altura) / 24f));

        // sem fonte o texto não é desenhado e a foto sairia sem proteção: melhor falhar
        if (!fonte.ContainsGlyphs(Texto))
            throw new InvalidOperationException("Nenhuma fonte disponível para a marca d'água.");

        using var sombra = new SKPaint { Color = SKColors.Black.WithAlpha(70), IsAntialias = true };
        using var frente = new SKPaint { Color = SKColors.White.WithAlpha(120), IsAntialias = true };

        var passoX = fonte.MeasureText(Texto) + fonte.Size * 1.2f;
        var passoY = fonte.Size * 2.8f;
        var alcance = (float)Math.Sqrt((double)largura * largura + (double)altura * altura) / 2;

        canvas.Save();
        canvas.Translate(largura / 2f, altura / 2f);
        canvas.RotateDegrees(-30);
        var linha = 0;
        for (var y = -alcance; y <= alcance; y += passoY, linha++)
        {
            // linhas alternadas deslocadas, para não sobrar um corredor limpo
            for (var x = -alcance - (linha % 2) * passoX / 2; x <= alcance; x += passoX)
            {
                canvas.DrawText(Texto, x + 2, y + 2, SKTextAlign.Left, fonte, sombra);
                canvas.DrawText(Texto, x, y, SKTextAlign.Left, fonte, frente);
            }
        }
        canvas.Restore();
    }
}
