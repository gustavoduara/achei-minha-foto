using AcheiMinhaFoto.Application.Autenticacao;
using AcheiMinhaFoto.Application.Comum;
using AcheiMinhaFoto.Domain.Usuarios;
using AcheiMinhaFoto.UnitTests.Fakes;

namespace AcheiMinhaFoto.UnitTests.Application;

public class AutenticacaoServiceTests
{
    private readonly RelogioFalso _relogio = new();
    private readonly UsuariosEmMemoria _usuarios = new();
    private readonly RefreshTokensEmMemoria _tokens = new();
    private readonly AutenticacaoService _servico;

    private static readonly CancellationToken Ct = CancellationToken.None;
    private static readonly CadastroRequest Cadastro = new("Ana", "ana@exemplo.com", "senha-bem-longa", Perfil.Fotografo);

    public AutenticacaoServiceTests() =>
        _servico = new(_usuarios, _tokens, new UnidadeEmMemoria(), new HashFalso(), new TokensFalsos(_relogio), _relogio);

    [Fact]
    public async Task Cadastro_grava_o_hash_e_abre_sessao()
    {
        var sessao = await _servico.CadastrarAsync(Cadastro, Ct);

        Assert.Equal("hash:senha-bem-longa", Assert.Single(_usuarios.Todos).SenhaHash);
        Assert.NotEqual(sessao.RefreshToken, Assert.Single(_tokens.Todos).TokenHash);
    }

    [Fact]
    public async Task Cadastro_recusa_email_repetido_mesmo_com_outra_caixa()
    {
        await _servico.CadastrarAsync(Cadastro, Ct);

        await Assert.ThrowsAsync<ConflitoException>(
            () => _servico.CadastrarAsync(Cadastro with { Email = "ANA@exemplo.com" }, Ct));
    }

    [Theory]
    [InlineData("ana@exemplo.com", "senha-errada")]
    [InlineData("ninguem@exemplo.com", "senha-bem-longa")]
    public async Task Login_invalido_responde_com_a_mesma_mensagem(string email, string senha)
    {
        await _servico.CadastrarAsync(Cadastro, Ct);

        var erro = await Assert.ThrowsAsync<NaoAutorizadoException>(
            () => _servico.EntrarAsync(new LoginRequest(email, senha), Ct));

        Assert.Equal("E-mail ou senha inválidos.", erro.Message);
    }

    [Fact]
    public async Task Renovar_troca_o_refresh_token()
    {
        var primeira = await _servico.CadastrarAsync(Cadastro, Ct);

        var segunda = await _servico.RenovarAsync(new RefreshRequest(primeira.RefreshToken), Ct);

        Assert.NotEqual(primeira.RefreshToken, segunda.RefreshToken);
        Assert.Single(_tokens.Todos, t => t.EstaAtivo(_relogio.Agora));
    }

    [Fact]
    public async Task Reutilizar_um_token_derruba_todas_as_sessoes()
    {
        var primeira = await _servico.CadastrarAsync(Cadastro, Ct);
        await _servico.RenovarAsync(new RefreshRequest(primeira.RefreshToken), Ct);

        await Assert.ThrowsAsync<NaoAutorizadoException>(
            () => _servico.RenovarAsync(new RefreshRequest(primeira.RefreshToken), Ct));

        Assert.DoesNotContain(_tokens.Todos, t => t.EstaAtivo(_relogio.Agora));
    }

    [Fact]
    public async Task Token_expirado_nao_renova()
    {
        var sessao = await _servico.CadastrarAsync(Cadastro, Ct);
        _relogio.Agora = _relogio.Agora.AddDays(8);

        await Assert.ThrowsAsync<NaoAutorizadoException>(
            () => _servico.RenovarAsync(new RefreshRequest(sessao.RefreshToken), Ct));
    }

    [Fact]
    public async Task Sair_invalida_o_token()
    {
        var sessao = await _servico.CadastrarAsync(Cadastro, Ct);

        await _servico.SairAsync(new RefreshRequest(sessao.RefreshToken), Ct);

        await Assert.ThrowsAsync<NaoAutorizadoException>(
            () => _servico.RenovarAsync(new RefreshRequest(sessao.RefreshToken), Ct));
    }
}
