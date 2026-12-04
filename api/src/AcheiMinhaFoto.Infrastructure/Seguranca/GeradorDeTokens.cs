using System.Buffers.Text;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using AcheiMinhaFoto.Application.Abstracoes;
using AcheiMinhaFoto.Domain.Usuarios;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace AcheiMinhaFoto.Infrastructure.Seguranca;

public sealed class GeradorDeTokens(IOptions<JwtOptions> options, TimeProvider relogio) : IGeradorDeTokens
{
    public const string ClaimPerfil = "perfil";

    private readonly JwtOptions _jwt = options.Value;

    public TokenDeAcesso GerarAcesso(Usuario usuario)
    {
        var agora = relogio.GetUtcNow();
        var expira = agora.AddMinutes(_jwt.MinutosDeAcesso);
        var descritor = new SecurityTokenDescriptor
        {
            Issuer = _jwt.Emissor,
            Audience = _jwt.Audiencia,
            IssuedAt = agora.UtcDateTime,
            NotBefore = agora.UtcDateTime,
            Expires = expira.UtcDateTime,
            Subject = new ClaimsIdentity(
            [
                new Claim(JwtRegisteredClaimNames.Sub, usuario.Id.ToString()),
                new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
                new Claim(ClaimPerfil, usuario.Perfil.ToString()),
            ]),
            SigningCredentials = new SigningCredentials(CriarChave(_jwt), SecurityAlgorithms.HmacSha256),
        };

        return new TokenDeAcesso(new JsonWebTokenHandler().CreateToken(descritor), expira);
    }

    public NovoRefreshToken GerarRefresh()
    {
        var valor = Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(32));
        return new NovoRefreshToken(valor, CalcularHash(valor), TimeSpan.FromDays(_jwt.DiasDeRefresh));
    }

    // o valor tem 256 bits aleatórios, então um hash simples basta: não há o que adivinhar
    public string CalcularHash(string refreshToken) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(refreshToken)));

    public static SymmetricSecurityKey CriarChave(JwtOptions jwt) => new(Encoding.UTF8.GetBytes(jwt.Chave));
}
