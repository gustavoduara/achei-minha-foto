using Microsoft.Extensions.Logging.Abstractions;
using AcheiMinhaFoto.Application.Comum;
using AcheiMinhaFoto.Application.Eventos;
using AcheiMinhaFoto.Domain.Comum;
using AcheiMinhaFoto.UnitTests.Fakes;

namespace AcheiMinhaFoto.UnitTests.Application;

public class EventoServiceTests
{
    private static readonly CancellationToken Ct = CancellationToken.None;
    private static readonly EventoRequest Request = new("Formatura", new DateOnly(2026, 12, 10), 15m);

    private readonly EventosEmMemoria _eventos = new();
    private readonly EventoService _servico;
    private readonly Solicitante _dona = new(Guid.NewGuid(), EhAdmin: false);
    private readonly Solicitante _outro = new(Guid.NewGuid(), EhAdmin: false);
    private readonly Solicitante _admin = new(Guid.NewGuid(), EhAdmin: true);

    private readonly IaFalsa _ia = new();

    public EventoServiceTests() =>
        _servico = new(_eventos, new FotosEmMemoria(), new ArmazenamentoEmMemoria(), new UnidadeEmMemoria(), _ia, new RelogioFalso(), NullLogger<EventoService>.Instance);

    [Fact]
    public async Task Outro_fotografo_nao_ve_nem_altera_o_evento()
    {
        var evento = await _servico.CriarAsync(Request, _dona, Ct);

        await Assert.ThrowsAsync<NaoEncontradoException>(() => _servico.ObterAsync(evento.Id, _outro, Ct));
        await Assert.ThrowsAsync<NaoEncontradoException>(() => _servico.AtualizarAsync(evento.Id, Request, _outro, Ct));
        await Assert.ThrowsAsync<NaoEncontradoException>(() => _servico.ExcluirAsync(evento.Id, _outro, Ct));
        Assert.Empty((await _servico.ListarAsync(1, 20, _outro, Ct)).Itens);
    }

    [Fact]
    public async Task Admin_enxerga_os_eventos_de_todos()
    {
        var evento = await _servico.CriarAsync(Request, _dona, Ct);

        Assert.Equal(evento.Id, (await _servico.ObterAsync(evento.Id, _admin, Ct)).Id);
        Assert.Single((await _servico.ListarAsync(1, 20, _admin, Ct)).Itens);
    }

    [Fact]
    public async Task Pagina_e_tamanho_sao_limitados()
    {
        var pagina = await _servico.ListarAsync(-3, 5000, _dona, Ct);

        Assert.Equal(1, pagina.Numero);
        Assert.Equal(EventoService.TamanhoMaximoDaPagina, pagina.Tamanho);
    }

    [Fact]
    public async Task So_rascunho_pode_ser_excluido()
    {
        var publicado = await _servico.CriarAsync(Request, _dona, Ct);
        await _servico.PublicarAsync(publicado.Id, _dona, Ct);
        var rascunho = await _servico.CriarAsync(Request, _dona, Ct);

        await Assert.ThrowsAsync<RegraDeNegocioException>(() => _servico.ExcluirAsync(publicado.Id, _dona, Ct));
        await _servico.ExcluirAsync(rascunho.Id, _dona, Ct);

        Assert.Equal(publicado.Id, Assert.Single(_eventos.Todos).Id);
    }

    [Fact]
    public async Task Excluir_evento_apaga_os_rostos_na_ia()
    {
        var evento = await _servico.CriarAsync(Request, _dona, Ct);

        await _servico.ExcluirAsync(evento.Id, _dona, Ct);

        Assert.Equal((evento.Id, (Guid?)null), Assert.Single(_ia.Exclusoes));
    }

    [Fact]
    public async Task Ia_fora_do_ar_nao_impede_excluir_o_evento()
    {
        var evento = await _servico.CriarAsync(Request, _dona, Ct);
        _ia.FalharAoExcluir = true;

        await _servico.ExcluirAsync(evento.Id, _dona, Ct);

        Assert.Empty((await _servico.ListarAsync(1, 20, _dona, Ct)).Itens);
    }
}
