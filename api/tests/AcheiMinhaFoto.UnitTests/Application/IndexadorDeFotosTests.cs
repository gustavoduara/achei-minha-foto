using AcheiMinhaFoto.Application.Abstracoes;
using AcheiMinhaFoto.Application.Indexacao;
using AcheiMinhaFoto.Domain.Fotos;
using AcheiMinhaFoto.UnitTests.Fakes;
using Microsoft.Extensions.Logging.Abstractions;

namespace AcheiMinhaFoto.UnitTests.Application;

public class IndexadorDeFotosTests
{
    private static readonly CancellationToken Ct = CancellationToken.None;

    private readonly FotosEmMemoria _fotos = new();
    private readonly ArmazenamentoEmMemoria _armazenamento = new();
    private readonly IaFalsa _ia = new();
    private readonly NotificadorFalso _notificador = new();
    private readonly RelogioFalso _relogio = new();
    private readonly IndexadorDeFotos _indexador;
    private readonly Foto _foto;

    public IndexadorDeFotosTests()
    {
        _foto = Foto.Criar(Guid.NewGuid(), "a.jpg", "jpg", "image/jpeg", 3, _relogio.Agora);
        _fotos.Adicionar(_foto);
        _armazenamento.Conteudos[(Repositorio.Originais, _foto.ChaveOriginal)] = [9, 9, 9];
        _indexador = new(_fotos, new UnidadeEmMemoria(), _armazenamento, _ia, _notificador, _relogio, NullLogger<IndexadorDeFotos>.Instance);
    }

    [Fact]
    public async Task Indexa_a_foto_e_guarda_a_quantidade_de_rostos()
    {
        var resultado = await _indexador.ProcessarAsync(_foto.Id, Ct);

        Assert.Equal(ResultadoDoProcessamento.Concluida, resultado);
        Assert.Equal(StatusFoto.Indexada, _foto.Status);
        Assert.Equal(2, _foto.QuantidadeRostos);
        Assert.Equal((_foto.EventoId, _foto.Id, 3), Assert.Single(_ia.Indexadas));
    }

    [Fact]
    public async Task Notifica_ao_iniciar_e_ao_concluir_com_o_resumo_do_evento()
    {
        await _indexador.ProcessarAsync(_foto.Id, Ct);

        Assert.Equal([StatusFoto.Processando, StatusFoto.Indexada], _notificador.Enviados.Select(e => e.Foto.Status));
        var resumo = _notificador.Enviados[^1].Resumo;
        Assert.Equal(new ResumoDoEvento(_foto.EventoId, 1, 0, 0, 1, 0), resumo);
    }

    [Fact]
    public async Task Foto_ja_indexada_e_ignorada_sem_chamar_a_ia()
    {
        await _indexador.ProcessarAsync(_foto.Id, Ct);
        _ia.Indexadas.Clear();

        var resultado = await _indexador.ProcessarAsync(_foto.Id, Ct);

        Assert.Equal(ResultadoDoProcessamento.Ignorada, resultado);
        Assert.Empty(_ia.Indexadas);
    }

    [Fact]
    public async Task Evento_sem_biometria_nao_e_indexado()
    {
        _fotos.SemBiometria.Add(_foto.Id);

        var resultado = await _indexador.ProcessarAsync(_foto.Id, Ct);

        Assert.Equal(ResultadoDoProcessamento.Ignorada, resultado);
        Assert.Equal(StatusFoto.Falhou, _foto.Status);
        Assert.Empty(_ia.Indexadas);
    }

    [Fact]
    public async Task Rostos_gravados_depois_da_exclusao_sao_apagados()
    {
        _ia.DuranteAIndexacao = () => _fotos.SemBiometria.Add(_foto.Id);

        var resultado = await _indexador.ProcessarAsync(_foto.Id, Ct);

        Assert.Equal(ResultadoDoProcessamento.Ignorada, resultado);
        Assert.Equal((_foto.EventoId, (Guid?)_foto.Id), Assert.Single(_ia.Exclusoes));
    }

    [Fact]
    public async Task Foto_excluida_e_ignorada() =>
        Assert.Equal(ResultadoDoProcessamento.Ignorada, await _indexador.ProcessarAsync(Guid.NewGuid(), Ct));

    [Fact]
    public async Task Falha_temporaria_deixa_a_foto_em_processamento_e_propaga()
    {
        _ia.Falhas.Enqueue(new FalhaTemporariaException("ia fora do ar"));

        await Assert.ThrowsAsync<FalhaTemporariaException>(() => _indexador.ProcessarAsync(_foto.Id, Ct));

        Assert.Equal(StatusFoto.Processando, _foto.Status);
    }

    [Fact]
    public async Task Original_ausente_e_falha_permanente()
    {
        _armazenamento.Conteudos.Clear();

        await Assert.ThrowsAsync<FalhaPermanenteException>(() => _indexador.ProcessarAsync(_foto.Id, Ct));
    }

    [Fact]
    public async Task Pode_tentar_de_novo_depois_de_uma_falha_temporaria()
    {
        _ia.Falhas.Enqueue(new FalhaTemporariaException("ia fora do ar"));
        await Assert.ThrowsAsync<FalhaTemporariaException>(() => _indexador.ProcessarAsync(_foto.Id, Ct));

        await _indexador.ProcessarAsync(_foto.Id, Ct);

        Assert.Equal(StatusFoto.Indexada, _foto.Status);
    }

    [Fact]
    public async Task Registrar_falha_marca_a_foto_e_notifica()
    {
        await _indexador.RegistrarFalhaAsync(_foto.Id, "imagem inválida", Ct);

        Assert.Equal(StatusFoto.Falhou, _foto.Status);
        Assert.Equal("imagem inválida", _foto.MotivoDaFalha);
        Assert.Equal("imagem inválida", _notificador.Enviados.Single().Foto.Motivo);
    }

    [Fact]
    public async Task Registrar_falha_nao_derruba_foto_ja_indexada()
    {
        await _indexador.ProcessarAsync(_foto.Id, Ct);

        await _indexador.RegistrarFalhaAsync(_foto.Id, "tardio", Ct);

        Assert.Equal(StatusFoto.Indexada, _foto.Status);
    }

    [Fact]
    public async Task Erro_ao_notificar_nao_atrapalha_a_indexacao()
    {
        _notificador.Falhar = true;

        await _indexador.ProcessarAsync(_foto.Id, Ct);

        Assert.Equal(StatusFoto.Indexada, _foto.Status);
    }
}
