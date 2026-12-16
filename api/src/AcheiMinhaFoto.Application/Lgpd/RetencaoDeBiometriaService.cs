using AcheiMinhaFoto.Application.Abstracoes;
using AcheiMinhaFoto.Application.Indexacao;
using AcheiMinhaFoto.Domain.Auditoria;
using Microsoft.Extensions.Logging;

namespace AcheiMinhaFoto.Application.Lgpd;

/// <summary>
/// Apaga os rostos dos eventos cujo prazo de retenção venceu e registra a prova. Se a IA estiver fora do
/// ar o evento continua vencido e a próxima execução tenta de novo, então nada fica para sempre.
/// </summary>
public class RetencaoDeBiometriaService(
    IEventoRepository eventos,
    IAuditoriaRepository auditoria,
    IUnidadeDeTrabalho unidade,
    IServicoDeIa ia,
    TimeProvider relogio,
    ILogger<RetencaoDeBiometriaService> log)
{
    public const int EventosPorExecucao = 50;

    /// <returns>Quantos eventos tiveram os rostos apagados.</returns>
    public async Task<int> ExecutarAsync(CancellationToken ct)
    {
        var agora = relogio.GetUtcNow();
        var vencidos = await eventos.ListarComBiometriaVencidaAsync(DateOnly.FromDateTime(agora.UtcDateTime), EventosPorExecucao, ct);

        var apagados = 0;
        foreach (var evento in vencidos)
        {
            try
            {
                var removidos = await ia.ExcluirEventoAsync(evento.Id, ct);
                evento.MarcarBiometriaExcluida(agora);
                auditoria.Adicionar(RegistroDeAuditoria.Registrar(TipoDeAuditoria.BiometriaDoEventoExcluida, evento.Id, null, removidos, agora));
                // um evento por vez: se o próximo falhar, este já está registrado
                await unidade.SalvarAsync(ct);
                // uma indexação em andamento pode ter gravado entre a exclusão e a marcação acima
                await ia.ExcluirEventoAsync(evento.Id, ct);
                apagados++;
                log.LogInformation("Rostos do evento {EventoId} apagados ao fim da retenção: {Quantidade}.", evento.Id, removidos);
            }
            catch (Exception erro) when (erro is not OperationCanceledException)
            {
                log.LogWarning(erro, "Não foi possível apagar os rostos do evento {EventoId}; tenta de novo na próxima execução.", evento.Id);
            }
        }

        return apagados;
    }
}
