namespace AcheiMinhaFoto.Application.Lgpd;

/// <param name="Comprovante">Guarde: é a única prova do consentimento e o que permite revogá-lo.</param>
public record ConsentimentoResponse(string Comprovante, string VersaoTermo, string Finalidade, DateTimeOffset RegistradoEm);

/// <summary>O que o convidado vê antes de aceitar: o evento e o termo, sem nada do fotógrafo.</summary>
/// <param name="ExcluirRostosEm">Dia em que os rostos do evento deixam de ser guardados.</param>
/// <param name="PrecoPorFoto">Só para exibir: o valor cobrado é sempre o do evento, lido no servidor.</param>
public record EventoPublicoResponse(
    string Nome, DateOnly Data, string? Local, string VersaoTermo, string Finalidade, DateOnly ExcluirRostosEm, decimal PrecoPorFoto);

public record FotoEncontradaResponse(Guid Id, string UrlMiniatura, string UrlVisualizacao);

public record BuscaResponse(int Total, IReadOnlyList<FotoEncontradaResponse> Fotos);

public record ExclusaoDoTitularResponse(int RostosRemovidos);

/// <summary>Uma selfie recebida, sem depender de tipos da camada web.</summary>
public record SelfieRecebida(long Tamanho, Func<Stream> Abrir);

public static class LimitesDaSelfie
{
    public const long BytesMaximos = 8 * 1024 * 1024;
}
