using AcheiMinhaFoto.Domain.Fotos;

namespace AcheiMinhaFoto.Application.Fotos;

/// <summary>Arquivo enviado, sem depender de tipos da camada web.</summary>
public record ArquivoRecebido(string Nome, long Tamanho, Func<Stream> Abrir);

public record FotoResponse(
    Guid Id,
    string NomeOriginal,
    StatusFoto Status,
    int QuantidadeRostos,
    long TamanhoBytes,
    DateTimeOffset CriadoEm,
    string UrlMiniatura,
    string UrlVisualizacao,
    string? MotivoDaFalha = null);

public record ArquivoRecusado(string Nome, string Motivo);

/// <summary>Cada arquivo do lote é aceito ou recusado por conta própria.</summary>
public record EnvioResponse(IReadOnlyList<FotoResponse> Aceitas, IReadOnlyList<ArquivoRecusado> Recusadas);

public record UrlTemporariaResponse(string Url, DateTimeOffset ExpiraEm);

public static class LimitesDeUpload
{
    public const int ArquivosPorLote = 20;
    public const long BytesPorArquivo = 15 * 1024 * 1024;

    // folga para os cabeçalhos do multipart
    public const long BytesPorRequisicao = ArquivosPorLote * BytesPorArquivo + 1024 * 1024;
}
