using System.Security.Cryptography;

namespace AcheiMinhaFoto.Domain.Eventos;

public static class CodigoAcesso
{
    // sem 0, O, 1, I e L, que são confundidos quando o convidado digita
    public const string Alfabeto = "23456789ABCDEFGHJKMNPQRSTUVWXYZ";
    public const int Tamanho = 8;

    public static string Gerar() => RandomNumberGenerator.GetString(Alfabeto, Tamanho);

    public static string Normalizar(string codigo) => codigo.Trim().ToUpperInvariant();
}
