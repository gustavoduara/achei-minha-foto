using AcheiMinhaFoto.Application.Comum;
using AcheiMinhaFoto.Application.Indexacao;
using AcheiMinhaFoto.Application.Lgpd;
using AcheiMinhaFoto.Domain.Comum;
using AcheiMinhaFoto.Domain.Eventos;

namespace AcheiMinhaFoto.UnitTests.Application;

public class BuscaPorSelfieServiceTests
{
    private static readonly CancellationToken Ct = CancellationToken.None;

    [Fact]
    public async Task Sem_consentimento_nao_busca_e_a_selfie_nem_chega_na_ia()
    {
        var f = new LgpdFixture();

        foreach (var comprovante in new string?[] { null, "", "lixo" })
            await Assert.ThrowsAsync<AcessoNegadoException>(() => f.Busca.BuscarAsync(f.Evento.CodigoAcesso, comprovante, LgpdFixture.Selfie(), Ct));

        Assert.Empty(f.Ia.Buscas);
    }

    [Fact]
    public async Task Consentimento_revogado_nao_busca()
    {
        var f = new LgpdFixture();
        var comprovante = await f.ComprovanteAsync();
        await f.Consentimento.RevogarAsync(comprovante, Ct);

        await Assert.ThrowsAsync<AcessoNegadoException>(() => f.Busca.BuscarAsync(f.Evento.CodigoAcesso, comprovante, LgpdFixture.Selfie(), Ct));

        Assert.Empty(f.Ia.Buscas);
    }

    [Fact]
    public async Task Consentimento_de_um_evento_nao_vale_em_outro()
    {
        var f = new LgpdFixture();
        var outro = Evento.Criar(f.Evento.FotografoId, new DadosEvento("Show", new DateOnly(2026, 12, 2), 10m), f.Relogio.Agora);
        outro.Publicar();
        f.Eventos.Adicionar(outro);
        var comprovanteDoPrimeiro = await f.ComprovanteAsync();

        await Assert.ThrowsAsync<AcessoNegadoException>(() => f.Busca.BuscarAsync(outro.CodigoAcesso, comprovanteDoPrimeiro, LgpdFixture.Selfie(), Ct));

        Assert.Empty(f.Ia.Buscas);
    }

    [Fact]
    public async Task Evento_que_nao_aceita_busca_responde_nao_encontrado_antes_de_olhar_o_consentimento()
    {
        var f = new LgpdFixture();
        var comprovante = await f.ComprovanteAsync();
        f.Evento.MarcarBiometriaExcluida(f.Relogio.Agora);

        await Assert.ThrowsAsync<NaoEncontradoException>(() => f.Busca.BuscarAsync(f.Evento.CodigoAcesso, comprovante, LgpdFixture.Selfie(), Ct));
        await Assert.ThrowsAsync<NaoEncontradoException>(() => f.Busca.BuscarAsync("XXXXXXXX", comprovante, LgpdFixture.Selfie(), Ct));
    }

    [Fact]
    public async Task Devolve_so_versoes_com_marca_dagua_na_ordem_da_ia()
    {
        var f = new LgpdFixture();
        var primeira = f.FotoIndexada();
        var segunda = f.FotoIndexada();
        f.Ia.Encontradas.AddRange([new FotoEncontrada(segunda.Id, 0.9), new FotoEncontrada(primeira.Id, 0.7)]);
        var comprovante = await f.ComprovanteAsync();

        var resposta = await f.Busca.BuscarAsync(f.Evento.CodigoAcesso, comprovante, LgpdFixture.Selfie(500), Ct);

        Assert.Equal(2, resposta.Total);
        Assert.Equal([segunda.Id, primeira.Id], resposta.Fotos.Select(x => x.Id));
        Assert.All(resposta.Fotos, x => Assert.DoesNotContain("originais", x.UrlVisualizacao + x.UrlMiniatura));
        Assert.Equal((f.Evento.Id, 500), Assert.Single(f.Ia.Buscas));
    }

    [Fact]
    public async Task Ignora_foto_de_outro_evento_mesmo_que_a_ia_devolva()
    {
        var f = new LgpdFixture();
        var outro = Evento.Criar(f.Evento.FotografoId, new DadosEvento("Show", new DateOnly(2026, 12, 2), 10m), f.Relogio.Agora);
        outro.Publicar();
        f.Eventos.Adicionar(outro);
        var minha = f.FotoIndexada();
        var alheia = f.FotoIndexada(outro);
        f.Ia.Encontradas.AddRange([new FotoEncontrada(alheia.Id, 0.99), new FotoEncontrada(minha.Id, 0.8)]);
        var comprovante = await f.ComprovanteAsync();

        var resposta = await f.Busca.BuscarAsync(f.Evento.CodigoAcesso, comprovante, LgpdFixture.Selfie(), Ct);

        Assert.Equal(minha.Id, Assert.Single(resposta.Fotos).Id);
    }

    [Fact]
    public async Task Sem_resultado_devolve_lista_vazia()
    {
        var f = new LgpdFixture();
        var comprovante = await f.ComprovanteAsync();

        var resposta = await f.Busca.BuscarAsync(f.Evento.CodigoAcesso, comprovante, LgpdFixture.Selfie(), Ct);

        Assert.Equal(0, resposta.Total);
        Assert.Empty(resposta.Fotos);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(LimitesDaSelfie.BytesMaximos + 1)]
    public async Task Recusa_selfie_vazia_ou_grande_demais_sem_chamar_a_ia(long tamanho)
    {
        var f = new LgpdFixture();
        var comprovante = await f.ComprovanteAsync();

        await Assert.ThrowsAsync<RegraDeNegocioException>(() =>
            f.Busca.BuscarAsync(f.Evento.CodigoAcesso, comprovante, new SelfieRecebida(tamanho, () => new MemoryStream()), Ct));

        Assert.Empty(f.Ia.Buscas);
    }

    [Fact]
    public async Task Selfie_recusada_pela_ia_chega_a_pessoa_e_ia_fora_do_ar_nao_vira_erro_de_negocio()
    {
        var f = new LgpdFixture();
        var comprovante = await f.ComprovanteAsync();

        f.Ia.FalhaNaBusca = new RegraDeNegocioException("Não encontramos um rosto na selfie.");
        var recusa = await Assert.ThrowsAsync<RegraDeNegocioException>(() =>
            f.Busca.BuscarAsync(f.Evento.CodigoAcesso, comprovante, LgpdFixture.Selfie(), Ct));
        f.Ia.FalhaNaBusca = new FalhaTemporariaException("fora do ar");
        await Assert.ThrowsAsync<FalhaTemporariaException>(() =>
            f.Busca.BuscarAsync(f.Evento.CodigoAcesso, comprovante, LgpdFixture.Selfie(), Ct));

        Assert.Equal("Não encontramos um rosto na selfie.", recusa.Message);
    }
}
