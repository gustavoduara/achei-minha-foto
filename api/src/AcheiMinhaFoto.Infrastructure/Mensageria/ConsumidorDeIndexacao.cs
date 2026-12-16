using AcheiMinhaFoto.Application.Comum;
using AcheiMinhaFoto.Application.Indexacao;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using RabbitMQ.Client.Exceptions;

namespace AcheiMinhaFoto.Infrastructure.Mensageria;

/// <summary>
/// Consome a fila de indexação dentro da API (ADR 6). A mensagem só recebe ack depois de tratada:
/// se o processo cair no meio, o broker a entrega de novo.
/// </summary>
public sealed class ConsumidorDeIndexacao(
    ConexaoRabbitMq conexao,
    PublicadorDeIndexacao publicador,
    IServiceScopeFactory escopos,
    IOptions<RabbitMqOptions> opcoes,
    ILogger<ConsumidorDeIndexacao> log) : BackgroundService
{
    private static readonly TimeSpan EsperaParaReconectar = TimeSpan.FromSeconds(5);

    private readonly PoliticaDeTentativas _politica = opcoes.Value.Politica();

    protected override async Task ExecuteAsync(CancellationToken parada)
    {
        // a API pode subir antes do broker: tenta de novo até conseguir
        while (!parada.IsCancellationRequested)
        {
            try
            {
                await ConsumirAsync(parada);
                // chegou aqui porque o canal ou a conexão caiu (o broker reiniciou, por exemplo)
                log.LogWarning("A conexão com o RabbitMQ caiu; reconectando em {Segundos} s.", EsperaParaReconectar.TotalSeconds);
                await Task.Delay(EsperaParaReconectar, parada);
            }
            catch (OperationCanceledException) when (parada.IsCancellationRequested)
            {
                return;
            }
            catch (Exception erro)
            {
                log.LogWarning(erro, "RabbitMQ indisponível; nova tentativa em {Segundos} s.", EsperaParaReconectar.TotalSeconds);
                await Task.Delay(EsperaParaReconectar, parada);
            }
        }
    }

    private async Task ConsumirAsync(CancellationToken parada)
    {
        var ligacao = await conexao.ObterAsync(parada);
        // sem isto o cliente entrega uma mensagem por vez, mesmo com o prefetch maior
        var opcoesDoCanal = new CreateChannelOptions(
            publisherConfirmationsEnabled: false,
            publisherConfirmationTrackingEnabled: false,
            consumerDispatchConcurrency: (ushort)opcoes.Value.Concorrencia);
        await using var canal = await ligacao.CreateChannelAsync(opcoesDoCanal, parada);
        await TopologiaDeIndexacao.DeclararAsync(canal, _politica, parada);
        await canal.BasicQosAsync(0, (ushort)opcoes.Value.Concorrencia, global: false, parada);

        var consumidor = new AsyncEventingBasicConsumer(canal);
        consumidor.ReceivedAsync += (_, entrega) => TratarAsync(canal, entrega, parada);
        await canal.BasicConsumeAsync(TopologiaDeIndexacao.FilaPrincipal, autoAck: false, consumidor, parada);
        log.LogInformation("Consumindo a fila {Fila} com {Concorrencia} em paralelo.", TopologiaDeIndexacao.FilaPrincipal, opcoes.Value.Concorrencia);

        // fica aqui enquanto o canal viver; se ele cair, volta para o laço, que reconecta e consome de novo
        var caiu = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        canal.ChannelShutdownAsync += (_, _) =>
        {
            caiu.TrySetResult();
            return Task.CompletedTask;
        };
        if (!canal.IsOpen)
            caiu.TrySetResult();
        await Task.WhenAny(caiu.Task, Task.Delay(Timeout.Infinite, parada));
        parada.ThrowIfCancellationRequested();
    }

    private async Task TratarAsync(IChannel canal, BasicDeliverEventArgs entrega, CancellationToken parada)
    {
        var correlacao = Correlacao.Definir(entrega.BasicProperties.CorrelationId);
        using var escopoDeLog = log.BeginScope(new Dictionary<string, object> { [Correlacao.Propriedade] = correlacao });
        try
        {
            await TratarEntregaAsync(canal, entrega, parada);
        }
        catch (Exception erro) when (erro is AlreadyClosedException or OperationInterruptedException)
        {
            // o canal caiu no meio da mensagem: sem ack, o broker a entrega de novo quando o consumo voltar
            log.LogWarning("O canal fechou antes de confirmar a mensagem; ela será entregue de novo.");
        }
    }

    private async Task TratarEntregaAsync(IChannel canal, BasicDeliverEventArgs entrega, CancellationToken parada)
    {
        try
        {
            var mensagem = PublicadorDeIndexacao.Ler(entrega.Body, entrega.BasicProperties.Headers);
            if (mensagem is null)
            {
                // ilegível: nunca vai melhorar, então vai direto para a fila de mortas
                log.LogError("Mensagem ilegível na fila de indexação; enviada para a fila de mortas.");
                await canal.BasicNackAsync(entrega.DeliveryTag, multiple: false, requeue: false, CancellationToken.None);
                return;
            }

            await ProcessarAsync(mensagem, parada);
            await canal.BasicAckAsync(entrega.DeliveryTag, multiple: false, CancellationToken.None);
        }
        catch (OperationCanceledException) when (parada.IsCancellationRequested)
        {
            // desligando: devolve a mensagem para outra instância (ou para depois do reinício)
            await canal.BasicNackAsync(entrega.DeliveryTag, multiple: false, requeue: true, CancellationToken.None);
        }
        catch (Exception erro)
        {
            // banco ou broker com problema: devolve a mensagem, com uma pausa para não girar em falso
            log.LogError(erro, "Falha de infraestrutura ao tratar a mensagem; devolvida à fila.");
            await Task.Delay(EsperaParaReconectar, CancellationToken.None);
            await canal.BasicNackAsync(entrega.DeliveryTag, multiple: false, requeue: true, CancellationToken.None);
        }
    }

    private async Task ProcessarAsync(MensagemDeIndexacao mensagem, CancellationToken parada)
    {
        await using var escopo = escopos.CreateAsyncScope();
        var indexador = escopo.ServiceProvider.GetRequiredService<IndexadorDeFotos>();
        try
        {
            await indexador.ProcessarAsync(mensagem.FotoId, parada);
        }
        catch (Exception erro) when (erro is not OperationCanceledException)
        {
            var decisao = DecisaoDeFalha.Decidir(erro, mensagem.Tentativa, _politica);
            if (decisao.Acao == AcaoAposFalha.Esperar)
            {
                log.LogWarning(erro, "Foto {FotoId}: tentativa {Tentativa} falhou; nova tentativa em {Espera}.",
                    mensagem.FotoId, mensagem.Tentativa, decisao.Espera);
                await publicador.PublicarNaEsperaAsync(mensagem with { Tentativa = mensagem.Tentativa + 1 }, decisao.Espera!.Value, parada);
                return;
            }

            log.LogError(erro, "Foto {FotoId}: desistindo depois de {Tentativa} tentativa(s).", mensagem.FotoId, mensagem.Tentativa);
            await indexador.RegistrarFalhaAsync(mensagem.FotoId, decisao.Motivo, parada);
            await publicador.PublicarNaFilaDeMortasAsync(mensagem, decisao.Motivo, parada);
        }
    }
}
