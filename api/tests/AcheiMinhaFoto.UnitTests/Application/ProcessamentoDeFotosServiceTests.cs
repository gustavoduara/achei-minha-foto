using AcheiMinhaFoto.Application.Comum;
using AcheiMinhaFoto.Application.Eventos;
using AcheiMinhaFoto.Application.Indexacao;
using AcheiMinhaFoto.Domain.Comum;
using AcheiMinhaFoto.Domain.Eventos;
using AcheiMinhaFoto.Domain.Fotos;
using AcheiMinhaFoto.UnitTests.Fakes;
using Microsoft.Extensions.Logging.Abstractions;

namespace AcheiMinhaFoto.UnitTests.Application;

public class ProcessamentoDeFotosServiceTests
{
    private static readonly CancellationToken Ct = CancellationToken.None;

    private readonly EventosEmMemoria _eventos = new();
    private readonly FotosEmMemoria _fotos = new();
    private readonly FilaFalsa _fila = new();
    private readonly RelogioFalso _relogio = new();
    private readonly Solicitante _dona = new(Guid.NewGuid(), EhAdmin: false);
    private readonly Solicitante _outro = new(Guid.NewGuid(), EhAdmin: false);
    private readonly Evento _evento;
    private readonly ProcessamentoDeFotosService _servico;

    public ProcessamentoDeFotosServiceTests()
    {
        _evento = Evento.Criar(_dona.UsuarioId, new DadosEvento("Show", new DateOnly(2026, 12, 1), 10m), _relogio.Agora);
        _eventos.Adicionar(_evento);
        _servico = new(_eventos, _fotos, new UnidadeEmMemoria(), _fila, _relogio, NullLogger<ProcessamentoDeFotosService>.Instance);
    }

    private Foto NovaFoto(StatusFoto estado = StatusFoto.Pendente)
    {
        var foto = Foto.Criar(_evento.Id, "a.jpg", "jpg", "image/jpeg", 1, _relogio.Agora);
        if (estado == StatusFoto.Falhou) foto.RegistrarFalha("erro", _relogio.Agora);
        if (estado is StatusFoto.Processando or StatusFoto.Indexada) foto.IniciarProcessamento(_relogio.Agora);
        if (estado == StatusFoto.Indexada) foto.ConcluirIndexacao(1, _relogio.Agora);
        _fotos.Adicionar(foto);
        return foto;
    }

    [Fact]
    public async Task Resumo_conta_as_fotos_por_estado()
    {
        NovaFoto(); NovaFoto(); NovaFoto(StatusFoto.Processando); NovaFoto(StatusFoto.Indexada); NovaFoto(StatusFoto.Falhou);

        var resumo = await _servico.ObterResumoAsync(_evento.Id, _dona, Ct);

        Assert.Equal(new ResumoDoEvento(_evento.Id, 5, 2, 1, 1, 1), resumo);
    }

    [Fact]
    public async Task Resumo_de_evento_sem_fotos_e_zerado() =>
        Assert.Equal(new ResumoDoEvento(_evento.Id, 0, 0, 0, 0, 0), await _servico.ObterResumoAsync(_evento.Id, _dona, Ct));

    [Fact]
    public async Task Outro_fotografo_nao_ve_o_resumo_nem_reprocessa()
    {
        var foto = NovaFoto(StatusFoto.Falhou);

        await Assert.ThrowsAsync<NaoEncontradoException>(() => _servico.ObterResumoAsync(_evento.Id, _outro, Ct));
        await Assert.ThrowsAsync<NaoEncontradoException>(() => _servico.ReprocessarFotoAsync(_evento.Id, foto.Id, _outro, Ct));
        await Assert.ThrowsAsync<NaoEncontradoException>(() => _servico.ReprocessarFalhasAsync(_evento.Id, _outro, Ct));
        Assert.Equal(StatusFoto.Falhou, foto.Status);
    }

    [Fact]
    public async Task Reprocessar_foto_volta_para_pendente_e_publica()
    {
        var foto = NovaFoto(StatusFoto.Falhou);

        var resposta = await _servico.ReprocessarFotoAsync(_evento.Id, foto.Id, _dona, Ct);

        Assert.Equal(1, resposta.Reenfileiradas);
        Assert.Equal(StatusFoto.Pendente, foto.Status);
        Assert.Equal(new MensagemDeIndexacao(foto.Id, _evento.Id), Assert.Single(_fila.Publicadas));
    }

    [Fact]
    public async Task So_reprocessa_foto_que_falhou()
    {
        var indexada = NovaFoto(StatusFoto.Indexada);

        await Assert.ThrowsAsync<RegraDeNegocioException>(() => _servico.ReprocessarFotoAsync(_evento.Id, indexada.Id, _dona, Ct));
        Assert.Empty(_fila.Publicadas);
    }

    [Fact]
    public async Task Foto_inexistente_ou_de_outro_evento_nao_e_encontrada() =>
        await Assert.ThrowsAsync<NaoEncontradoException>(() => _servico.ReprocessarFotoAsync(_evento.Id, Guid.NewGuid(), _dona, Ct));

    [Fact]
    public async Task Reprocessar_falhas_enfileira_todas_e_so_elas()
    {
        var f1 = NovaFoto(StatusFoto.Falhou);
        var f2 = NovaFoto(StatusFoto.Falhou);
        NovaFoto(StatusFoto.Indexada);

        var resposta = await _servico.ReprocessarFalhasAsync(_evento.Id, _dona, Ct);

        Assert.Equal(2, resposta.Reenfileiradas);
        Assert.Equal([f1.Id, f2.Id], _fila.Publicadas.Select(m => m.FotoId));
        Assert.All([f1, f2], f => Assert.Equal(StatusFoto.Pendente, f.Status));
    }

    [Fact]
    public async Task Sem_falhas_nao_ha_o_que_reprocessar()
    {
        NovaFoto(StatusFoto.Indexada);

        Assert.Equal(0, (await _servico.ReprocessarFalhasAsync(_evento.Id, _dona, Ct)).Reenfileiradas);
        Assert.Empty(_fila.Publicadas);
    }

    [Fact]
    public async Task Fila_fora_do_ar_deixa_a_foto_pendente_para_a_varredura()
    {
        var foto = NovaFoto(StatusFoto.Falhou);
        _fila.Fora = true;

        var resposta = await _servico.ReprocessarFotoAsync(_evento.Id, foto.Id, _dona, Ct);

        Assert.Equal(1, resposta.Reenfileiradas);
        Assert.Equal(StatusFoto.Pendente, foto.Status);
    }
}
