using AcheiMinhaFoto.Application.Comum;
using AcheiMinhaFoto.Application.Lgpd;
using AcheiMinhaFoto.Domain.Auditoria;

namespace AcheiMinhaFoto.UnitTests.Application;

public class ExclusaoDoTitularServiceTests
{
    private static readonly CancellationToken Ct = CancellationToken.None;

    [Fact]
    public async Task Apaga_os_rostos_da_ia_revoga_o_consentimento_e_audita_sem_dado_pessoal()
    {
        var f = new LgpdFixture();
        f.Ia.RostosDoTitular = 3;
        var comprovante = await f.ComprovanteAsync();

        var resposta = await f.Exclusao.SolicitarAsync(f.Evento.CodigoAcesso, comprovante, LgpdFixture.Selfie(700), Ct);

        Assert.Equal(3, resposta.RostosRemovidos);
        Assert.Equal((f.Evento.Id, 700), Assert.Single(f.Ia.ExclusoesDoTitular));
        Assert.False(f.Consentimentos.Todos.Single().EstaAtivo);
        var registro = Assert.Single(f.Auditoria.Todos, a => a.Tipo == TipoDeAuditoria.ExclusaoPedidaPeloTitular);
        Assert.Equal(3, registro.Quantidade);
        Assert.Equal(f.Evento.Id, registro.EventoId);
    }

    [Fact]
    public async Task Quem_ja_revogou_ainda_pode_pedir_a_exclusao()
    {
        var f = new LgpdFixture();
        var comprovante = await f.ComprovanteAsync();
        await f.Consentimento.RevogarAsync(comprovante, Ct);

        var resposta = await f.Exclusao.SolicitarAsync(f.Evento.CodigoAcesso, comprovante, LgpdFixture.Selfie(), Ct);

        Assert.Equal(f.Ia.RostosDoTitular, resposta.RostosRemovidos);
    }

    [Fact]
    public async Task Sem_comprovante_valido_nada_e_apagado()
    {
        var f = new LgpdFixture();
        await f.ComprovanteAsync();

        await Assert.ThrowsAsync<AcessoNegadoException>(() => f.Exclusao.SolicitarAsync(f.Evento.CodigoAcesso, null, LgpdFixture.Selfie(), Ct));
        await Assert.ThrowsAsync<AcessoNegadoException>(() => f.Exclusao.SolicitarAsync(f.Evento.CodigoAcesso, "lixo", LgpdFixture.Selfie(), Ct));

        Assert.Empty(f.Ia.ExclusoesDoTitular);
    }

    [Fact]
    public async Task Comprovante_de_outro_evento_nao_apaga_neste()
    {
        var f = new LgpdFixture();
        var outro = new LgpdFixture();
        f.Eventos.Adicionar(outro.Evento);
        var comprovanteDoOutro = await outro.ComprovanteAsync();
        f.Consentimentos.Todos.AddRange(outro.Consentimentos.Todos);

        await Assert.ThrowsAsync<AcessoNegadoException>(() =>
            f.Exclusao.SolicitarAsync(f.Evento.CodigoAcesso, comprovanteDoOutro, LgpdFixture.Selfie(), Ct));

        Assert.Empty(f.Ia.ExclusoesDoTitular);
    }

    [Fact]
    public async Task Evento_inexistente_e_nao_encontrado()
    {
        var f = new LgpdFixture();
        var comprovante = await f.ComprovanteAsync();

        await Assert.ThrowsAsync<NaoEncontradoException>(() => f.Exclusao.SolicitarAsync("XXXXXXXX", comprovante, LgpdFixture.Selfie(), Ct));
    }

    [Fact]
    public async Task Com_a_biometria_do_evento_ja_apagada_so_revoga()
    {
        var f = new LgpdFixture();
        var comprovante = await f.ComprovanteAsync();
        f.Evento.MarcarBiometriaExcluida(f.Relogio.Agora);

        var resposta = await f.Exclusao.SolicitarAsync(f.Evento.CodigoAcesso, comprovante, LgpdFixture.Selfie(), Ct);

        Assert.Equal(0, resposta.RostosRemovidos);
        Assert.Empty(f.Ia.ExclusoesDoTitular);
        Assert.False(f.Consentimentos.Todos.Single().EstaAtivo);
    }
}
