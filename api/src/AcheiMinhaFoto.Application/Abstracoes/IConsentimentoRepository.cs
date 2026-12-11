using AcheiMinhaFoto.Domain.Consentimentos;

namespace AcheiMinhaFoto.Application.Abstracoes;

public interface IConsentimentoRepository
{
    Task<ConsentimentoLGPD?> ObterPorIdAsync(Guid id, CancellationToken ct);
    void Adicionar(ConsentimentoLGPD consentimento);
}
