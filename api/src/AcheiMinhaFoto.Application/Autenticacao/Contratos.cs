using AcheiMinhaFoto.Domain.Usuarios;

namespace AcheiMinhaFoto.Application.Autenticacao;

public record CadastroRequest(string Nome, string Email, string Senha, Perfil Perfil);

public record LoginRequest(string Email, string Senha);

public record RefreshRequest(string RefreshToken);

public record UsuarioResponse(Guid Id, string Nome, string Email, Perfil Perfil)
{
    public static UsuarioResponse De(Usuario usuario) => new(usuario.Id, usuario.Nome, usuario.Email, usuario.Perfil);
}

public record TokensResponse(string AccessToken, DateTimeOffset ExpiraEm, string RefreshToken, UsuarioResponse Usuario);
