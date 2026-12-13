using System.Security.Cryptography;
using System.Text;

namespace AcheiMinhaFoto.Application.Lgpd;

/// <summary>
/// O comprovante é a prova do consentimento, no formato <c>{id}.{segredo}</c>. O banco guarda só o hash
/// do segredo: quem lê o banco não consegue usar o comprovante de ninguém.
/// </summary>
public static class Comprovante
{
    public static (string Segredo, string Hash) NovoSegredo()
    {
        var segredo = Base64Url(RandomNumberGenerator.GetBytes(32));
        return (segredo, Hash(segredo));
    }

    public static string Montar(Guid consentimentoId, string segredo) => $"{consentimentoId:N}.{segredo}";

    public static string Hash(string segredo) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(segredo)));

    /// <summary>Lê o texto recebido; devolve falso para qualquer coisa que não tenha o formato esperado.</summary>
    public static bool TentarLer(string? texto, out Guid consentimentoId, out string hashDoSegredo)
    {
        consentimentoId = Guid.Empty;
        hashDoSegredo = "";
        if (string.IsNullOrWhiteSpace(texto) || texto.Length > 100)
            return false;

        var partes = texto.Trim().Split('.');
        if (partes.Length != 2 || partes[0].Length != 32 || partes[1].Length != 43
            || !Guid.TryParseExact(partes[0], "N", out consentimentoId))
            return false;

        hashDoSegredo = Hash(partes[1]);
        return true;
    }

    private static string Base64Url(byte[] bytes) => Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
}
