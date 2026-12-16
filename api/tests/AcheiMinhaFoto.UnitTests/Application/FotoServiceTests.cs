using Microsoft.Extensions.Logging.Abstractions;
using AcheiMinhaFoto.Application.Comum;
using AcheiMinhaFoto.Application.Eventos;
using AcheiMinhaFoto.Application.Fotos;
using AcheiMinhaFoto.Domain.Comum;
using AcheiMinhaFoto.Domain.Eventos;
using AcheiMinhaFoto.Application.Indexacao;
using AcheiMinhaFoto.UnitTests.Fakes;

namespace AcheiMinhaFoto.UnitTests.Application;

public class FotoServiceTests
{
    private static readonly CancellationToken Ct = CancellationToken.None;

    private readonly EventosEmMemoria _eventos = new();
    private readonly FotosEmMemoria _fotos = new();
    private readonly ArmazenamentoEmMemoria _armazenamento = new();
    private readonly FilaFalsa _fila = new();
    private readonly IaFalsa _ia = new();
    private readonly Solicitante _dona = new(Guid.NewGuid(), EhAdmin: false);
    private readonly Evento _evento;
    private readonly FotoService _servico;

    public FotoServiceTests()
    {
        _evento = Evento.Criar(_dona.UsuarioId, new DadosEvento("Show", new DateOnly(2026, 12, 1), 10m), DateTimeOffset.UnixEpoch);
        _eventos.Adicionar(_evento);
        _servico = new(_eventos, _fotos, new UnidadeEmMemoria(), _armazenamento, new ProcessadorFalso(), _fila, _ia, new RelogioFalso(), NullLogger<FotoService>.Instance);
    }

    private static ArquivoRecebido Arquivo(string nome = "a.jpg", byte primeiroByte = 1, long? tamanho = null)
    {
        byte[] bytes = [primeiroByte, 2, 3];
        return new(nome, tamanho ?? bytes.Length, () => new MemoryStream(bytes));
    }

    [Fact]
    public async Task Guarda_as_tres_versoes()
    {
        var envio = await _servico.EnviarAsync(_evento.Id, [Arquivo()], _dona, Ct);

        Assert.Single(envio.Aceitas);
        Assert.Equal(3, _armazenamento.Arquivos.Count);
    }

    [Fact]
    public async Task Um_arquivo_ruim_nao_derruba_o_lote()
    {
        var envio = await _servico.EnviarAsync(_evento.Id,
            [Arquivo("ruim.jpg", primeiroByte: 0), Arquivo("boa.jpg"), Arquivo("enorme.jpg", tamanho: LimitesDeUpload.BytesPorArquivo + 1), Arquivo("vazia.jpg", tamanho: 0)],
            _dona, Ct);

        Assert.Equal("boa.jpg", Assert.Single(envio.Aceitas).NomeOriginal);
        Assert.Equal(["ruim.jpg", "enorme.jpg", "vazia.jpg"], envio.Recusadas.Select(r => r.Nome));
    }

    [Fact]
    public async Task Limita_a_quantidade_por_lote()
    {
        var arquivos = Enumerable.Range(0, LimitesDeUpload.ArquivosPorLote + 1).Select(_ => Arquivo()).ToList();

        await Assert.ThrowsAsync<RegraDeNegocioException>(() => _servico.EnviarAsync(_evento.Id, arquivos, _dona, Ct));
        await Assert.ThrowsAsync<RegraDeNegocioException>(() => _servico.EnviarAsync(_evento.Id, [], _dona, Ct));
    }

    [Fact]
    public async Task Outro_fotografo_nao_envia_nem_lista()
    {
        var outro = new Solicitante(Guid.NewGuid(), EhAdmin: false);

        await Assert.ThrowsAsync<NaoEncontradoException>(() => _servico.EnviarAsync(_evento.Id, [Arquivo()], outro, Ct));
        await Assert.ThrowsAsync<NaoEncontradoException>(() => _servico.ListarAsync(_evento.Id, 1, 10, outro, Ct));
        Assert.Empty(_armazenamento.Arquivos);
    }

    [Fact]
    public async Task Falha_ao_gravar_no_banco_remove_os_arquivos_enviados()
    {
        _fotos.FalharAoAdicionar = true;

        await Assert.ThrowsAsync<InvalidOperationException>(() => _servico.EnviarAsync(_evento.Id, [Arquivo()], _dona, Ct));

        Assert.Empty(_armazenamento.Arquivos);
    }

    [Fact]
    public async Task Foto_vendida_nao_pode_ser_excluida()
    {
        var foto = (await _servico.EnviarAsync(_evento.Id, [Arquivo()], _dona, Ct)).Aceitas[0];
        _fotos.Vendidas.Add(foto.Id);

        await Assert.ThrowsAsync<ConflitoException>(() => _servico.ExcluirAsync(_evento.Id, foto.Id, _dona, Ct));
        Assert.Equal(3, _armazenamento.Arquivos.Count);
    }

    [Fact]
    public async Task Excluir_apaga_o_registro_e_os_arquivos()
    {
        var foto = (await _servico.EnviarAsync(_evento.Id, [Arquivo()], _dona, Ct)).Aceitas[0];

        await _servico.ExcluirAsync(_evento.Id, foto.Id, _dona, Ct);

        Assert.Empty(_fotos.Todas);
        Assert.Empty(_armazenamento.Arquivos);
    }

    [Fact]
    public async Task Publica_na_fila_cada_foto_aceita_e_so_ela()
    {
        var envio = await _servico.EnviarAsync(_evento.Id, [Arquivo("boa.jpg"), Arquivo("ruim.jpg", primeiroByte: 0)], _dona, Ct);

        var publicada = Assert.Single(_fila.Publicadas);
        Assert.Equal(envio.Aceitas[0].Id, publicada.FotoId);
        Assert.Equal(_evento.Id, publicada.EventoId);
        Assert.Equal(1, publicada.Tentativa);
    }

    [Fact]
    public async Task Fila_fora_do_ar_nao_perde_a_foto()
    {
        _fila.Fora = true;

        var envio = await _servico.EnviarAsync(_evento.Id, [Arquivo()], _dona, Ct);

        Assert.Single(envio.Aceitas);
        Assert.Equal(AcheiMinhaFoto.Domain.Fotos.StatusFoto.Pendente, Assert.Single(_fotos.Todas).Status);
        Assert.Equal(3, _armazenamento.Arquivos.Count);
    }

    [Fact]
    public async Task Excluir_foto_apaga_os_rostos_na_ia()
    {
        var foto = (await _servico.EnviarAsync(_evento.Id, [Arquivo()], _dona, Ct)).Aceitas.Single();

        await _servico.ExcluirAsync(_evento.Id, foto.Id, _dona, Ct);

        // duas passadas: a segunda cobre uma indexação simultânea
        Assert.Equal([(_evento.Id, (Guid?)foto.Id), (_evento.Id, foto.Id)], _ia.Exclusoes);
    }

    [Fact]
    public async Task Com_a_ia_fora_do_ar_a_foto_fica_para_o_fotografo_tentar_de_novo()
    {
        var foto = (await _servico.EnviarAsync(_evento.Id, [Arquivo()], _dona, Ct)).Aceitas.Single();
        _ia.FalharAoExcluir = true;

        await Assert.ThrowsAsync<FalhaTemporariaException>(() => _servico.ExcluirAsync(_evento.Id, foto.Id, _dona, Ct));

        Assert.Single(_fotos.Todas);
        Assert.NotEmpty(_armazenamento.Arquivos);
    }
}
