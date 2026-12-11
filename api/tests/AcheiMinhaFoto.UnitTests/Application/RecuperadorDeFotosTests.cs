using AcheiMinhaFoto.Application.Indexacao;
using AcheiMinhaFoto.Domain.Fotos;
using AcheiMinhaFoto.UnitTests.Fakes;
using Microsoft.Extensions.Logging.Abstractions;

namespace AcheiMinhaFoto.UnitTests.Application;

public class RecuperadorDeFotosTests
{
    private static readonly CancellationToken Ct = CancellationToken.None;

    private readonly FotosEmMemoria _fotos = new();
    private readonly FilaFalsa _fila = new();
    private readonly RelogioFalso _relogio = new();
    private readonly RecuperadorDeFotos _recuperador;

    public RecuperadorDeFotosTests() =>
        _recuperador = new(_fotos, new UnidadeEmMemoria(), _fila, _relogio, NullLogger<RecuperadorDeFotos>.Instance);

    private Foto NovaFoto()
    {
        var foto = Foto.Criar(Guid.NewGuid(), "a.jpg", "jpg", "image/jpeg", 1, _relogio.Agora);
        _fotos.Adicionar(foto);
        return foto;
    }

    [Fact]
    public async Task Foto_pendente_recente_nao_e_republicada()
    {
        NovaFoto();
        _relogio.Agora += TimeSpan.FromSeconds(30);

        Assert.Equal(0, await _recuperador.RecuperarAsync(Ct));
        Assert.Empty(_fila.Publicadas);
    }

    [Fact]
    public async Task Foto_pendente_ha_mais_de_um_minuto_volta_para_a_fila()
    {
        var foto = NovaFoto();
        _relogio.Agora += TimeSpan.FromMinutes(2);

        Assert.Equal(1, await _recuperador.RecuperarAsync(Ct));

        Assert.Equal(new MensagemDeIndexacao(foto.Id, foto.EventoId), Assert.Single(_fila.Publicadas));
    }

    [Fact]
    public async Task A_proxima_varredura_nao_republica_a_mesma_foto()
    {
        NovaFoto();
        _relogio.Agora += TimeSpan.FromMinutes(2);
        await _recuperador.RecuperarAsync(Ct);

        _relogio.Agora += TimeSpan.FromSeconds(30);

        Assert.Equal(0, await _recuperador.RecuperarAsync(Ct));
        Assert.Single(_fila.Publicadas);
    }

    [Fact]
    public async Task Foto_travada_em_processamento_so_volta_depois_de_dez_minutos()
    {
        var foto = NovaFoto();
        foto.IniciarProcessamento(_relogio.Agora);

        _relogio.Agora += TimeSpan.FromMinutes(5);
        Assert.Equal(0, await _recuperador.RecuperarAsync(Ct));

        _relogio.Agora += TimeSpan.FromMinutes(6);
        Assert.Equal(1, await _recuperador.RecuperarAsync(Ct));
    }

    [Fact]
    public async Task Fotos_indexadas_e_que_falharam_nao_voltam_para_a_fila()
    {
        var indexada = NovaFoto();
        indexada.IniciarProcessamento(_relogio.Agora);
        indexada.ConcluirIndexacao(1, _relogio.Agora);
        NovaFoto().RegistrarFalha("erro", _relogio.Agora);
        _relogio.Agora += TimeSpan.FromHours(1);

        Assert.Equal(0, await _recuperador.RecuperarAsync(Ct));
    }

    [Fact]
    public async Task Broker_fora_do_ar_nao_derruba_a_varredura_e_tenta_na_proxima()
    {
        var foto = NovaFoto();
        _relogio.Agora += TimeSpan.FromMinutes(2);
        _fila.Fora = true;

        Assert.Equal(0, await _recuperador.RecuperarAsync(Ct));

        _fila.Fora = false;
        Assert.Equal(1, await _recuperador.RecuperarAsync(Ct));
        Assert.Equal(foto.Id, _fila.Publicadas.Single().FotoId);
    }
}
