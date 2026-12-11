namespace AcheiMinhaFoto.Application.Lgpd;

/// <param name="Comprovante">Guarde: é a única prova do consentimento e o que permite revogá-lo.</param>
public record ConsentimentoResponse(string Comprovante, string VersaoTermo, string Finalidade, DateTimeOffset RegistradoEm);

public record FotoEncontradaResponse(Guid Id, string UrlMiniatura, string UrlVisualizacao);

public record BuscaResponse(int Total, IReadOnlyList<FotoEncontradaResponse> Fotos);

public record ExclusaoDoTitularResponse(int RostosRemovidos);

/// <summary>Uma selfie recebida, sem depender de tipos da camada web.</summary>
public record SelfieRecebida(long Tamanho, Func<Stream> Abrir);

public static class LimitesDaSelfie
{
    public const long BytesMaximos = 8 * 1024 * 1024;
}
