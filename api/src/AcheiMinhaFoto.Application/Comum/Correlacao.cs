namespace AcheiMinhaFoto.Application.Comum;

/// <summary>
/// O identificador que acompanha uma operação da requisição até o fim do processamento em segundo plano
/// (ADR 21). Segue o fluxo assíncrono: quem o define o vê, e também tudo o que for chamado dali.
/// </summary>
public static class Correlacao
{
    public const string Cabecalho = "X-Correlation-Id";
    public const string Propriedade = "CorrelationId";

    private static readonly AsyncLocal<string?> Valor = new();

    public static string? Atual => Valor.Value;

    /// <summary>
    /// Passa a usar o identificador recebido, se for seguro escrevê-lo em log; senão cria outro.
    /// </summary>
    public static string Definir(string? recebido = null) => Valor.Value = Aceitavel(recebido) ? recebido! : Guid.NewGuid().ToString("N");

    public static bool Aceitavel(string? valor) =>
        valor is { Length: >= 8 and <= 64 } && valor.All(c => char.IsAsciiLetterOrDigit(c) || c is '.' or '_' or '-');
}
