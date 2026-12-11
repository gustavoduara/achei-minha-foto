namespace AcheiMinhaFoto.Application.Lgpd;

/// <summary>
/// O termo que o convidado aceita antes de enviar a selfie. Mudou o texto, muda a versão: o
/// consentimento guarda qual versão a pessoa viu. O texto completo está em docs/LGPD.md.
/// </summary>
public static class TermoDePrivacidade
{
    public const string VersaoAtual = "1.0";

    public const string Finalidade =
        "Comparar o seu rosto, na selfie, com os rostos das fotos deste evento para mostrar as fotos em que você aparece. " +
        "A selfie não é guardada. Os rostos das fotos ficam armazenados até o fim do prazo de retenção do evento.";
}
