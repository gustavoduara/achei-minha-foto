using AcheiMinhaFoto.Domain.Comum;

namespace AcheiMinhaFoto.Domain.Consentimentos;

/// <summary>Registro de que um convidado aceitou o tratamento da selfie para um evento.</summary>
public class ConsentimentoLGPD : Entidade
{
    public const int TamanhoMaximoVersao = 20;
    public const int TamanhoMaximoFinalidade = 500;

    public Guid EventoId { get; private set; }
    public string VersaoTermo { get; private set; } = null!;
    public string Finalidade { get; private set; } = null!;
    public DateTimeOffset? RevogadoEm { get; private set; }
    public bool EstaAtivo => RevogadoEm is null;

    private ConsentimentoLGPD() { }

    public static ConsentimentoLGPD Registrar(Guid eventoId, string versaoTermo, string finalidade, DateTimeOffset agora) => new()
    {
        EventoId = eventoId,
        VersaoTermo = Garantir.Texto(versaoTermo, "Versão do termo", TamanhoMaximoVersao),
        Finalidade = Garantir.Texto(finalidade, "Finalidade", TamanhoMaximoFinalidade),
        CriadoEm = agora,
    };

    public void Revogar(DateTimeOffset agora) => RevogadoEm ??= agora;
}
