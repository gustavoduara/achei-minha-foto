using AcheiMinhaFoto.Domain.Usuarios;

namespace AcheiMinhaFoto.Application.Abstracoes;

public record TokenDeAcesso(string Valor, DateTimeOffset ExpiraEm);

public record NovoRefreshToken(string Valor, string Hash, TimeSpan Validade);

public interface IGeradorDeTokens
{
    TokenDeAcesso GerarAcesso(Usuario usuario);
    NovoRefreshToken GerarRefresh();
    string CalcularHash(string refreshToken);
}
