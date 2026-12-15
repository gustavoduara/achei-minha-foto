using AcheiMinhaFoto.Application.Abstracoes;
using AcheiMinhaFoto.Application.Comum;
using AcheiMinhaFoto.Domain.Auditoria;
using AcheiMinhaFoto.Domain.Consentimentos;
using AcheiMinhaFoto.Domain.Eventos;

namespace AcheiMinhaFoto.Application.Lgpd;

/// <summary>Registro e revogação do consentimento do convidado, que não tem conta.</summary>
public class ConsentimentoService(
    IEventoRepository eventos,
    IConsentimentoRepository consentimentos,
    IAuditoriaRepository auditoria,
    IUnidadeDeTrabalho unidade,
    ValidadorDeConsentimento validador,
    TimeProvider relogio)
{
    /// <summary>Dados para a página do convidado. Segue a mesma regra de 404 do consentimento.</summary>
    public async Task<EventoPublicoResponse> ObterEventoAsync(string codigoAcesso, CancellationToken ct)
    {
        var evento = await eventos.ObterPorCodigoAsync(CodigoAcesso.Normalizar(codigoAcesso), ct);
        if (evento is not { AceitaBusca: true })
            throw new NaoEncontradoException("Evento não encontrado.");

        return new EventoPublicoResponse(
            evento.Nome, evento.Data, evento.Local, TermoDePrivacidade.VersaoAtual, TermoDePrivacidade.Finalidade,
            evento.ExcluirBiometriaEm, evento.PrecoPorFoto);
    }

    public async Task<ConsentimentoResponse> RegistrarAsync(string codigoAcesso, CancellationToken ct)
    {
        var evento = await eventos.ObterPorCodigoAsync(CodigoAcesso.Normalizar(codigoAcesso), ct);
        if (evento is not { AceitaBusca: true })
            throw new NaoEncontradoException("Evento não encontrado.");

        var agora = relogio.GetUtcNow();
        var (segredo, hash) = Comprovante.NovoSegredo();
        var consentimento = ConsentimentoLGPD.Registrar(
            evento.Id, TermoDePrivacidade.VersaoAtual, TermoDePrivacidade.Finalidade, hash, agora);
        consentimentos.Adicionar(consentimento);
        auditoria.Adicionar(RegistroDeAuditoria.Registrar(TipoDeAuditoria.ConsentimentoRegistrado, evento.Id, consentimento.Id, 1, agora));
        await unidade.SalvarAsync(ct);

        return new ConsentimentoResponse(
            Comprovante.Montar(consentimento.Id, segredo), consentimento.VersaoTermo, consentimento.Finalidade, agora);
    }

    /// <summary>Revogar é idempotente: repetir não muda a data nem cria outro registro de auditoria.</summary>
    public async Task RevogarAsync(string? comprovante, CancellationToken ct)
    {
        if (!Comprovante.TentarLer(comprovante, out var id, out _))
            throw new AcessoNegadoException(ValidadorDeConsentimento.MensagemDeNegacao);

        var existente = await consentimentos.ObterPorIdAsync(id, ct)
            ?? throw new AcessoNegadoException(ValidadorDeConsentimento.MensagemDeNegacao);
        var consentimento = await validador.ValidarAsync(comprovante, existente.EventoId, exigirAtivo: false, ct);
        if (!consentimento.EstaAtivo)
            return;

        var agora = relogio.GetUtcNow();
        consentimento.Revogar(agora);
        auditoria.Adicionar(RegistroDeAuditoria.Registrar(TipoDeAuditoria.ConsentimentoRevogado, consentimento.EventoId, consentimento.Id, 1, agora));
        await unidade.SalvarAsync(ct);
    }
}
