using AcheiMinhaFoto.Application.Lgpd;
using AcheiMinhaFoto.Domain.Eventos;
using AcheiMinhaFoto.Domain.Fotos;
using AcheiMinhaFoto.UnitTests.Fakes;

namespace AcheiMinhaFoto.UnitTests.Application;

/// <summary>Cenário comum dos testes de LGPD: um evento publicado, com serviços ligados a fakes.</summary>
internal sealed class LgpdFixture
{
    public readonly EventosEmMemoria Eventos = new();
    public readonly FotosEmMemoria Fotos = new();
    public readonly ConsentimentosEmMemoria Consentimentos = new();
    public readonly AuditoriaEmMemoria Auditoria = new();
    public readonly UnidadeEmMemoria Unidade = new();
    public readonly ArmazenamentoEmMemoria Armazenamento = new();
    public readonly IaFalsa Ia = new();
    public readonly RelogioFalso Relogio = new();
    public readonly ValidadorDeConsentimento Validador;
    public readonly Evento Evento;

    public LgpdFixture(bool publicado = true)
    {
        Evento = Evento.Criar(Guid.NewGuid(), new DadosEvento("Corrida", new DateOnly(2026, 12, 1), 10m), Relogio.Agora);
        if (publicado)
            Evento.Publicar();
        Eventos.Adicionar(Evento);
        Validador = new ValidadorDeConsentimento(Consentimentos);
    }

    public ConsentimentoService Consentimento => new(Eventos, Consentimentos, Auditoria, Unidade, Validador, Relogio);

    public BuscaPorSelfieService Busca => new(Eventos, Fotos, Armazenamento, Ia, Validador);

    public ExclusaoDoTitularService Exclusao => new(Eventos, Auditoria, Unidade, Ia, Validador, Relogio);

    public static SelfieRecebida Selfie(int bytes = 1000) => new(bytes, () => new MemoryStream(new byte[bytes]));

    public Foto FotoIndexada(Evento? evento = null)
    {
        var foto = Foto.Criar((evento ?? Evento).Id, "a.jpg", "jpg", "image/jpeg", 1, Relogio.Agora);
        foto.IniciarProcessamento(Relogio.Agora);
        foto.ConcluirIndexacao(1, Relogio.Agora);
        Fotos.Adicionar(foto);
        return foto;
    }

    public async Task<string> ComprovanteAsync(Evento? evento = null) =>
        (await Consentimento.RegistrarAsync((evento ?? Evento).CodigoAcesso, CancellationToken.None)).Comprovante;
}
