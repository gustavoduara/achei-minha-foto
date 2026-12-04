using AcheiMinhaFoto.Application.Abstracoes;
using AcheiMinhaFoto.Application.Comum;
using AcheiMinhaFoto.Domain.Usuarios;

namespace AcheiMinhaFoto.Application.Autenticacao;

public class AutenticacaoService(
    IUsuarioRepository usuarios,
    IRefreshTokenRepository refreshTokens,
    IUnidadeDeTrabalho unidade,
    IHashDeSenha hashDeSenha,
    IGeradorDeTokens tokens,
    TimeProvider relogio)
{
    private const string CredenciaisInvalidas = "E-mail ou senha inválidos.";
    private const string SessaoInvalida = "Sessão inválida. Entre novamente.";

    public async Task<TokensResponse> CadastrarAsync(CadastroRequest request, CancellationToken ct)
    {
        if (await usuarios.ObterPorEmailAsync(request.Email, ct) is not null)
            throw new ConflitoException("Já existe uma conta com este e-mail.");

        var usuario = Usuario.Criar(request.Nome, request.Email, hashDeSenha.Gerar(request.Senha), request.Perfil, relogio.GetUtcNow());
        usuarios.Adicionar(usuario);

        return await AbrirSessaoAsync(usuario, ct);
    }

    public async Task<TokensResponse> EntrarAsync(LoginRequest request, CancellationToken ct)
    {
        var usuario = await usuarios.ObterPorEmailAsync(request.Email, ct);
        if (usuario is null)
        {
            // gasta o mesmo tempo de uma conferência, para a demora não revelar quem tem conta
            hashDeSenha.Gerar(request.Senha);
            throw new NaoAutorizadoException(CredenciaisInvalidas);
        }

        if (!hashDeSenha.Conferir(usuario.SenhaHash, request.Senha))
            throw new NaoAutorizadoException(CredenciaisInvalidas);

        return await AbrirSessaoAsync(usuario, ct);
    }

    public async Task<TokensResponse> RenovarAsync(RefreshRequest request, CancellationToken ct)
    {
        var agora = relogio.GetUtcNow();
        var atual = await refreshTokens.ObterPorHashAsync(tokens.CalcularHash(request.RefreshToken), ct)
            ?? throw new NaoAutorizadoException(SessaoInvalida);

        if (atual.RevogadoEm is not null)
        {
            // um token já usado reapareceu: pode ter sido copiado, então todas as sessões caem
            await refreshTokens.RevogarTodosDoUsuarioAsync(atual.UsuarioId, agora, ct);
            throw new NaoAutorizadoException(SessaoInvalida);
        }

        if (!atual.EstaAtivo(agora) || !await refreshTokens.TentarConsumirAsync(atual.Id, agora, ct))
            throw new NaoAutorizadoException(SessaoInvalida);

        var usuario = await usuarios.ObterPorIdAsync(atual.UsuarioId, ct)
            ?? throw new NaoAutorizadoException(SessaoInvalida);

        return await AbrirSessaoAsync(usuario, ct);
    }

    /// <summary>Encerrar uma sessão que não existe também é sucesso.</summary>
    public async Task SairAsync(RefreshRequest request, CancellationToken ct)
    {
        var token = await refreshTokens.ObterPorHashAsync(tokens.CalcularHash(request.RefreshToken), ct);
        if (token is not null)
            await refreshTokens.TentarConsumirAsync(token.Id, relogio.GetUtcNow(), ct);
    }

    public async Task<UsuarioResponse> ObterAsync(Guid usuarioId, CancellationToken ct) =>
        UsuarioResponse.De(await usuarios.ObterPorIdAsync(usuarioId, ct)
            ?? throw new NaoEncontradoException("Usuário não encontrado."));

    private async Task<TokensResponse> AbrirSessaoAsync(Usuario usuario, CancellationToken ct)
    {
        var acesso = tokens.GerarAcesso(usuario);
        var refresh = tokens.GerarRefresh();
        refreshTokens.Adicionar(RefreshToken.Criar(usuario.Id, refresh.Hash, relogio.GetUtcNow(), refresh.Validade));
        await unidade.SalvarAsync(ct);

        return new TokensResponse(acesso.Valor, acesso.ExpiraEm, refresh.Valor, UsuarioResponse.De(usuario));
    }
}
