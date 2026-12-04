using AcheiMinhaFoto.Domain.Comum;

namespace AcheiMinhaFoto.Domain.Usuarios;

/// <summary>Token de renovação de sessão. Só o hash é guardado.</summary>
public class RefreshToken : Entidade
{
    public Guid UsuarioId { get; private set; }
    public string TokenHash { get; private set; } = null!;
    public DateTimeOffset ExpiraEm { get; private set; }
    public DateTimeOffset? RevogadoEm { get; private set; }

    private RefreshToken() { }

    public static RefreshToken Criar(Guid usuarioId, string tokenHash, DateTimeOffset agora, TimeSpan validade) => new()
    {
        UsuarioId = usuarioId,
        TokenHash = tokenHash,
        CriadoEm = agora,
        ExpiraEm = agora.Add(validade),
    };

    public bool EstaAtivo(DateTimeOffset agora) => RevogadoEm is null && agora < ExpiraEm;

    public void Revogar(DateTimeOffset agora) => RevogadoEm ??= agora;
}
