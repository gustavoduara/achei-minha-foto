using AcheiMinhaFoto.Application.Comum;
using AcheiMinhaFoto.Application.Lgpd;
using AcheiMinhaFoto.Domain.Auditoria;

namespace AcheiMinhaFoto.UnitTests.Application;

public class ConsentimentoServiceTests
{
    private static readonly CancellationToken Ct = CancellationToken.None;

    [Fact]
    public async Task Registra_com_versao_do_termo_finalidade_e_data_e_guarda_so_o_hash()
    {
        var f = new LgpdFixture();

        var resposta = await f.Consentimento.RegistrarAsync(f.Evento.CodigoAcesso, Ct);

        var gravado = Assert.Single(f.Consentimentos.Todos);
        Assert.Equal(TermoDePrivacidade.VersaoAtual, resposta.VersaoTermo);
        Assert.Equal(TermoDePrivacidade.Finalidade, gravado.Finalidade);
        Assert.Equal(f.Relogio.Agora, gravado.CriadoEm);
        Assert.Equal(f.Evento.Id, gravado.EventoId);
        Assert.DoesNotContain(resposta.Comprovante.Split('.')[1], gravado.SegredoHash);
        Assert.Equal(TipoDeAuditoria.ConsentimentoRegistrado, Assert.Single(f.Auditoria.Todos).Tipo);
    }

    [Fact]
    public async Task Mostra_o_evento_o_termo_e_o_dia_do_fim_da_guarda_sem_registrar_nada()
    {
        var f = new LgpdFixture();

        var resposta = await f.Consentimento.ObterEventoAsync($" {f.Evento.CodigoAcesso.ToLowerInvariant()} ", Ct);

        Assert.Equal("Corrida", resposta.Nome);
        Assert.Equal(TermoDePrivacidade.VersaoAtual, resposta.VersaoTermo);
        Assert.Equal(TermoDePrivacidade.Finalidade, resposta.Finalidade);
        Assert.Equal(f.Evento.ExcluirBiometriaEm, resposta.ExcluirRostosEm);
        Assert.Empty(f.Consentimentos.Todos);
        Assert.Empty(f.Auditoria.Todos);
    }

    [Fact]
    public async Task Dados_do_evento_nao_aparecem_para_rascunho_encerrado_ou_inexistente()
    {
        var rascunho = new LgpdFixture(publicado: false);
        var encerrado = new LgpdFixture();
        encerrado.Evento.Encerrar();

        await Assert.ThrowsAsync<NaoEncontradoException>(() => rascunho.Consentimento.ObterEventoAsync(rascunho.Evento.CodigoAcesso, Ct));
        await Assert.ThrowsAsync<NaoEncontradoException>(() => encerrado.Consentimento.ObterEventoAsync(encerrado.Evento.CodigoAcesso, Ct));
        await Assert.ThrowsAsync<NaoEncontradoException>(() => new LgpdFixture().Consentimento.ObterEventoAsync("XXXXXXXX", Ct));
    }

    [Fact]
    public async Task Aceita_o_codigo_em_minusculas_e_com_espacos()
    {
        var f = new LgpdFixture();

        await f.Consentimento.RegistrarAsync($"  {f.Evento.CodigoAcesso.ToLowerInvariant()} ", Ct);

        Assert.Single(f.Consentimentos.Todos);
    }

    [Fact]
    public async Task Evento_inexistente_ou_que_nao_aceita_busca_responde_igual()
    {
        var rascunho = new LgpdFixture(publicado: false);
        var encerrado = new LgpdFixture();
        encerrado.Evento.Encerrar();
        var apagado = new LgpdFixture();
        apagado.Evento.MarcarBiometriaExcluida(apagado.Relogio.Agora);

        var mensagens = new List<string>
        {
            (await Assert.ThrowsAsync<NaoEncontradoException>(() => new LgpdFixture().Consentimento.RegistrarAsync("XXXXXXXX", Ct))).Message,
            (await Assert.ThrowsAsync<NaoEncontradoException>(() => rascunho.Consentimento.RegistrarAsync(rascunho.Evento.CodigoAcesso, Ct))).Message,
            (await Assert.ThrowsAsync<NaoEncontradoException>(() => encerrado.Consentimento.RegistrarAsync(encerrado.Evento.CodigoAcesso, Ct))).Message,
            (await Assert.ThrowsAsync<NaoEncontradoException>(() => apagado.Consentimento.RegistrarAsync(apagado.Evento.CodigoAcesso, Ct))).Message,
        };

        Assert.Single(mensagens.Distinct());
        Assert.Empty(rascunho.Consentimentos.Todos);
    }

    [Fact]
    public async Task Revoga_e_audita_uma_vez_so()
    {
        var f = new LgpdFixture();
        var comprovante = await f.ComprovanteAsync();

        await f.Consentimento.RevogarAsync(comprovante, Ct);
        f.Relogio.Agora = f.Relogio.Agora.AddHours(1);
        await f.Consentimento.RevogarAsync(comprovante, Ct);

        var gravado = Assert.Single(f.Consentimentos.Todos);
        Assert.False(gravado.EstaAtivo);
        Assert.Equal(f.Relogio.Agora.AddHours(-1), gravado.RevogadoEm);
        Assert.Single(f.Auditoria.Todos, a => a.Tipo == TipoDeAuditoria.ConsentimentoRevogado);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("lixo")]
    public async Task Revogar_com_comprovante_malformado_e_negado(string? comprovante)
    {
        var f = new LgpdFixture();

        await Assert.ThrowsAsync<AcessoNegadoException>(() => f.Consentimento.RevogarAsync(comprovante, Ct));
    }

    [Fact]
    public async Task Segredo_errado_nao_revoga()
    {
        var f = new LgpdFixture();
        var comprovante = await f.ComprovanteAsync();
        var id = comprovante.Split('.')[0];
        var (outroSegredo, _) = Comprovante.NovoSegredo();

        await Assert.ThrowsAsync<AcessoNegadoException>(() => f.Consentimento.RevogarAsync($"{id}.{outroSegredo}", Ct));

        Assert.True(f.Consentimentos.Todos.Single().EstaAtivo);
    }

    [Fact]
    public async Task Comprovante_inexistente_nao_revoga_nada()
    {
        var f = new LgpdFixture();
        var (segredo, _) = Comprovante.NovoSegredo();

        await Assert.ThrowsAsync<AcessoNegadoException>(() => f.Consentimento.RevogarAsync(Comprovante.Montar(Guid.NewGuid(), segredo), Ct));
    }
}
