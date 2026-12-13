using AcheiMinhaFoto.Application.Abstracoes;
using AcheiMinhaFoto.Application.Comum;
using AcheiMinhaFoto.Application.Indexacao;
using AcheiMinhaFoto.Domain.Auditoria;
using AcheiMinhaFoto.Domain.Eventos;

namespace AcheiMinhaFoto.Application.Lgpd;

/// <summary>
/// O pedido de exclusão do titular: apaga da IA os rostos parecidos com a selfie (e só eles) e
/// revoga o consentimento. Vale mesmo depois de revogar, para quem revogou e depois pede a exclusão.
/// </summary>
public class ExclusaoDoTitularService(
    IEventoRepository eventos,
    IAuditoriaRepository auditoria,
    IUnidadeDeTrabalho unidade,
    IServicoDeIa ia,
    ValidadorDeConsentimento validador,
    TimeProvider relogio)
{
    public async Task<ExclusaoDoTitularResponse> SolicitarAsync(
        string codigoAcesso, string? comprovante, SelfieRecebida selfie, CancellationToken ct)
    {
        var evento = await eventos.ObterPorCodigoAsync(CodigoAcesso.Normalizar(codigoAcesso), ct)
            ?? throw new NaoEncontradoException("Evento não encontrado.");
        var consentimento = await validador.ValidarAsync(comprovante, evento.Id, exigirAtivo: false, ct);

        var bytes = await BuscaPorSelfieService.LerSelfieAsync(selfie, ct);
        // com a biometria do evento já apagada não resta nada a remover: só falta revogar
        var removidos = evento.BiometriaExcluidaEm is null ? await ia.ExcluirRostosDoTitularAsync(evento.Id, bytes, ct) : 0;

        var agora = relogio.GetUtcNow();
        consentimento.Revogar(agora);
        auditoria.Adicionar(RegistroDeAuditoria.Registrar(
            TipoDeAuditoria.ExclusaoPedidaPeloTitular, evento.Id, consentimento.Id, removidos, agora));
        await unidade.SalvarAsync(ct);

        return new ExclusaoDoTitularResponse(removidos);
    }
}
