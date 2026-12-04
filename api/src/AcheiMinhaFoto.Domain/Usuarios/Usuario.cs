using AcheiMinhaFoto.Domain.Comum;

namespace AcheiMinhaFoto.Domain.Usuarios;

public class Usuario : Entidade
{
    public const int TamanhoMaximoNome = 120;
    public const int TamanhoMaximoEmail = 254;

    public string Nome { get; private set; } = null!;
    public string Email { get; private set; } = null!;
    public string SenhaHash { get; private set; } = null!;
    public Perfil Perfil { get; private set; }

    private Usuario() { }

    public static Usuario Criar(string nome, string email, string senhaHash, Perfil perfil, DateTimeOffset agora)
    {
        if (!Enum.IsDefined(perfil))
            throw new RegraDeNegocioException("Perfil inválido.");
        if (string.IsNullOrWhiteSpace(senhaHash))
            throw new RegraDeNegocioException("Senha é obrigatória.");

        return new Usuario
        {
            Nome = Garantir.Texto(nome, "Nome", TamanhoMaximoNome),
            Email = NormalizarEmail(Garantir.Texto(email, "E-mail", TamanhoMaximoEmail)),
            SenhaHash = senhaHash,
            Perfil = perfil,
            CriadoEm = agora,
        };
    }

    /// <summary>Forma única do e-mail, usada para gravar e para procurar.</summary>
    public static string NormalizarEmail(string email) => email.Trim().ToLowerInvariant();
}
