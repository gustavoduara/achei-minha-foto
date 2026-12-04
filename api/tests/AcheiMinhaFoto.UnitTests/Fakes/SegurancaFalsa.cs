using AcheiMinhaFoto.Application.Abstracoes;
using AcheiMinhaFoto.Domain.Usuarios;

namespace AcheiMinhaFoto.UnitTests.Fakes;

internal sealed class HashFalso : IHashDeSenha
{
    public string Gerar(string senha) => "hash:" + senha;

    public bool Conferir(string hash, string senha) => hash == Gerar(senha);
}

internal sealed class TokensFalsos(RelogioFalso relogio) : IGeradorDeTokens
{
    private int _contador;

    public TokenDeAcesso GerarAcesso(Usuario usuario) => new("acesso-" + usuario.Id, relogio.Agora.AddMinutes(15));

    public NovoRefreshToken GerarRefresh()
    {
        var valor = "refresh-" + ++_contador;
        return new NovoRefreshToken(valor, CalcularHash(valor), TimeSpan.FromDays(7));
    }

    public string CalcularHash(string refreshToken) => "h-" + refreshToken;
}
