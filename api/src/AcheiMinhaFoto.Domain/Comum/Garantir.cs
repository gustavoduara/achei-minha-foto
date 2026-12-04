namespace AcheiMinhaFoto.Domain.Comum;

internal static class Garantir
{
    public static string Texto(string? valor, string campo, int maximo)
    {
        var texto = valor?.Trim();
        if (string.IsNullOrEmpty(texto))
            throw new RegraDeNegocioException($"{campo} é obrigatório.");
        if (texto.Length > maximo)
            throw new RegraDeNegocioException($"{campo} deve ter no máximo {maximo} caracteres.");
        return texto;
    }

    public static string? TextoOpcional(string? valor, string campo, int maximo) =>
        string.IsNullOrWhiteSpace(valor) ? null : Texto(valor, campo, maximo);
}
