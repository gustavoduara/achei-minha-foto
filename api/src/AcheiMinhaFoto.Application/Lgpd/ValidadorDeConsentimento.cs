using AcheiMinhaFoto.Application.Abstracoes;
using AcheiMinhaFoto.Application.Comum;
using AcheiMinhaFoto.Domain.Consentimentos;

namespace AcheiMinhaFoto.Application.Lgpd;

/// <summary>
/// Decide se um comprovante vale para um evento. Comprovante ausente, malformado, de outro evento ou com
/// segredo errado recebem a mesma resposta, para não ensinar a quem tenta adivinhar.
/// </summary>
public class ValidadorDeConsentimento(IConsentimentoRepository consentimentos)
{
    public const string MensagemDeNegacao = "É preciso aceitar o termo de privacidade deste evento antes de continuar.";

    public async Task<ConsentimentoLGPD> ValidarAsync(string? comprovante, Guid eventoId, bool exigirAtivo, CancellationToken ct)
    {
        if (!Comprovante.TentarLer(comprovante, out var id, out var hash))
            throw new AcessoNegadoException(MensagemDeNegacao);

        var consentimento = await consentimentos.ObterPorIdAsync(id, ct);
        if (consentimento is null
            || consentimento.EventoId != eventoId
            || !consentimento.ConfereCom(hash)
            || (exigirAtivo && !consentimento.EstaAtivo))
        {
            throw new AcessoNegadoException(MensagemDeNegacao);
        }

        return consentimento;
    }
}
