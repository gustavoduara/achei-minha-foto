using AcheiMinhaFoto.Application.Abstracoes;
using Microsoft.AspNetCore.Identity;

namespace AcheiMinhaFoto.Infrastructure.Seguranca;

/// <summary>PBKDF2 com sal por senha, pela implementação do ASP.NET Core Identity.</summary>
public sealed class HashDeSenha : IHashDeSenha
{
    private readonly PasswordHasher<object> _hasher = new();
    private static readonly object SemUsuario = new();

    public string Gerar(string senha) => _hasher.HashPassword(SemUsuario, senha);

    public bool Conferir(string hash, string senha) =>
        _hasher.VerifyHashedPassword(SemUsuario, hash, senha) != PasswordVerificationResult.Failed;
}
