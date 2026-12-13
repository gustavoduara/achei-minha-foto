using AcheiMinhaFoto.Domain.Fotos;

namespace AcheiMinhaFoto.Application.Indexacao;

/// <summary>Pedido para indexar uma foto. A fila só carrega ids: o estado verdadeiro está no banco.</summary>
/// <param name="Tentativa">Começa em 1 e sobe a cada retentativa.</param>
public record MensagemDeIndexacao(Guid FotoId, Guid EventoId, int Tentativa = 1);

public record ResultadoDaIndexacao(int RostosDetectados, int RostosIndexados);

public enum ResultadoDoProcessamento
{
    Concluida,

    /// <summary>A foto já estava indexada ou foi excluída; nada a fazer.</summary>
    Ignorada,
}

/// <summary>Estado de uma foto, enviado ao navegador a cada mudança.</summary>
public record FotoAtualizada(Guid EventoId, Guid FotoId, StatusFoto Status, int QuantidadeRostos, string? Motivo);

public record ResumoDoEvento(Guid EventoId, int Total, int Pendentes, int Processando, int Indexadas, int Falharam);

public record ProgressoDoEvento(FotoAtualizada Foto, ResumoDoEvento Resumo);

/// <summary>Cliente do serviço de IA.</summary>
public interface IServicoDeIa
{
    /// <exception cref="FalhaTemporariaException">O serviço está fora do ar ou ocupado: vale tentar de novo.</exception>
    /// <exception cref="FalhaPermanenteException">A imagem não serve: tentar de novo não adianta.</exception>
    Task<ResultadoDaIndexacao> IndexarAsync(Guid eventoId, Guid fotoId, byte[] imagem, string tipoConteudo, CancellationToken ct);

    Task ExcluirFotoAsync(Guid eventoId, Guid fotoId, CancellationToken ct);

    /// <returns>Quantos rostos foram apagados.</returns>
    Task<int> ExcluirEventoAsync(Guid eventoId, CancellationToken ct);

    /// <summary>Compara a selfie, que existe só em memória, com os rostos do evento.</summary>
    /// <exception cref="Domain.Comum.RegraDeNegocioException">A selfie não serve (sem rosto, vários rostos, rosto pequeno).</exception>
    /// <exception cref="FalhaTemporariaException">O serviço está fora do ar ou ocupado.</exception>
    Task<IReadOnlyList<FotoEncontrada>> BuscarAsync(Guid eventoId, byte[] selfie, CancellationToken ct);

    /// <summary>Apaga os rostos do evento parecidos com a selfie, a pedido do titular.</summary>
    /// <returns>Quantos rostos foram apagados.</returns>
    Task<int> ExcluirRostosDoTitularAsync(Guid eventoId, byte[] selfie, CancellationToken ct);
}

public record FotoEncontrada(Guid FotoId, double Similaridade);

public interface IFilaDeIndexacao
{
    /// <summary>Só retorna depois que o broker confirmou o recebimento.</summary>
    Task PublicarAsync(MensagemDeIndexacao mensagem, CancellationToken ct);
}

public interface INotificadorDeProgresso
{
    Task NotificarAsync(ProgressoDoEvento progresso, CancellationToken ct);
}

/// <summary>Problema passageiro: a mensagem volta para a fila com espera.</summary>
public class FalhaTemporariaException(string mensagem, Exception? causa = null) : Exception(mensagem, causa);

/// <summary>Problema que repetir não resolve: a foto vai direto para a fila de mortas.</summary>
public class FalhaPermanenteException(string mensagem, Exception? causa = null) : Exception(mensagem, causa);
