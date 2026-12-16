using AcheiMinhaFoto.Application.Lgpd;
using AcheiMinhaFoto.Domain.Auditoria;
using AcheiMinhaFoto.Domain.Eventos;
using Microsoft.Extensions.Logging.Abstractions;

namespace AcheiMinhaFoto.UnitTests.Application;

public class RetencaoDeBiometriaServiceTests
{
    private static readonly CancellationToken Ct = CancellationToken.None;

    private static RetencaoDeBiometriaService Servico(LgpdFixture f) =>
        new(f.Eventos, f.Auditoria, f.Unidade, f.Ia, f.Relogio, NullLogger<RetencaoDeBiometriaService>.Instance);

    // o evento do cenário é de 2026-12-01 com 30 dias de retenção: vence em 2026-12-31
    private static void ChegaA(LgpdFixture f, DateOnly dia) => f.Relogio.Agora = new DateTimeOffset(dia.ToDateTime(new TimeOnly(3, 0)), TimeSpan.Zero);

    [Fact]
    public async Task Nao_apaga_antes_do_prazo()
    {
        var f = new LgpdFixture();
        ChegaA(f, new DateOnly(2026, 12, 30));

        Assert.Equal(0, await Servico(f).ExecutarAsync(Ct));

        Assert.Empty(f.Ia.Exclusoes);
        Assert.Null(f.Evento.BiometriaExcluidaEm);
    }

    [Fact]
    public async Task Apaga_no_dia_do_vencimento_marca_o_evento_e_registra_a_prova()
    {
        var f = new LgpdFixture();
        f.Ia.RostosDoEvento = 17;
        ChegaA(f, new DateOnly(2026, 12, 31));

        Assert.Equal(1, await Servico(f).ExecutarAsync(Ct));

        Assert.Equal([(f.Evento.Id, (Guid?)null), (f.Evento.Id, null)], f.Ia.Exclusoes);
        Assert.NotNull(f.Evento.BiometriaExcluidaEm);
        var registro = Assert.Single(f.Auditoria.Todos);
        Assert.Equal(TipoDeAuditoria.BiometriaDoEventoExcluida, registro.Tipo);
        Assert.Equal(17, registro.Quantidade);
        Assert.Equal(f.Evento.Id, registro.EventoId);
    }

    [Fact]
    public async Task Rodar_de_novo_nao_apaga_nem_audita_duas_vezes()
    {
        var f = new LgpdFixture();
        ChegaA(f, new DateOnly(2027, 2, 1));

        await Servico(f).ExecutarAsync(Ct);
        Assert.Equal(0, await Servico(f).ExecutarAsync(Ct));

        Assert.Equal(2, f.Ia.Exclusoes.Count);
        Assert.Single(f.Auditoria.Todos);
    }

    [Fact]
    public async Task Se_a_ia_estiver_fora_nada_e_marcado_e_a_proxima_execucao_tenta_de_novo()
    {
        var f = new LgpdFixture();
        ChegaA(f, new DateOnly(2027, 2, 1));
        f.Ia.FalharAoExcluir = true;

        Assert.Equal(0, await Servico(f).ExecutarAsync(Ct));
        Assert.Null(f.Evento.BiometriaExcluidaEm);
        Assert.Empty(f.Auditoria.Todos);

        f.Ia.FalharAoExcluir = false;
        Assert.Equal(1, await Servico(f).ExecutarAsync(Ct));
        Assert.NotNull(f.Evento.BiometriaExcluidaEm);
    }

    [Fact]
    public async Task Um_evento_que_falha_nao_impede_os_outros()
    {
        var f = new LgpdFixture();
        var outro = Evento.Criar(f.Evento.FotografoId, new DadosEvento("Show", new DateOnly(2026, 12, 2), 10m), f.Relogio.Agora);
        f.Eventos.Adicionar(outro);
        ChegaA(f, new DateOnly(2027, 2, 1));
        var ia = new FalhaSoNoPrimeiro(f.Evento.Id);
        var servico = new RetencaoDeBiometriaService(f.Eventos, f.Auditoria, f.Unidade, ia, f.Relogio, NullLogger<RetencaoDeBiometriaService>.Instance);

        Assert.Equal(1, await servico.ExecutarAsync(Ct));

        Assert.Null(f.Evento.BiometriaExcluidaEm);
        Assert.NotNull(outro.BiometriaExcluidaEm);
    }

    private sealed class FalhaSoNoPrimeiro(Guid eventoQueFalha) : AcheiMinhaFoto.Application.Indexacao.IServicoDeIa
    {
        public Task<int> ExcluirEventoAsync(Guid eventoId, CancellationToken ct) =>
            eventoId == eventoQueFalha ? throw new AcheiMinhaFoto.Application.Indexacao.FalhaTemporariaException("fora") : Task.FromResult(1);

        public Task<AcheiMinhaFoto.Application.Indexacao.ResultadoDaIndexacao> IndexarAsync(Guid e, Guid f, byte[] i, string t, CancellationToken ct) => throw new NotSupportedException();
        public Task ExcluirFotoAsync(Guid e, Guid f, CancellationToken ct) => throw new NotSupportedException();
        public Task<IReadOnlyList<AcheiMinhaFoto.Application.Indexacao.FotoEncontrada>> BuscarAsync(Guid e, byte[] s, CancellationToken ct) => throw new NotSupportedException();
        public Task<int> ExcluirRostosDoTitularAsync(Guid e, byte[] s, CancellationToken ct) => throw new NotSupportedException();
    }
}
