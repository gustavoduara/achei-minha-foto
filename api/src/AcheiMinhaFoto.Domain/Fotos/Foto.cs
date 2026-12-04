using AcheiMinhaFoto.Domain.Comum;

namespace AcheiMinhaFoto.Domain.Fotos;

public class Foto : Entidade
{
    public const int TamanhoMaximoNomeOriginal = 255;

    public Guid EventoId { get; private set; }
    public string NomeOriginal { get; private set; } = null!;
    public string ChaveOriginal { get; private set; } = null!;
    public string? ChaveMiniatura { get; private set; }
    public string? ChaveMarcaDagua { get; private set; }
    public string TipoConteudo { get; private set; } = null!;
    public long TamanhoBytes { get; private set; }
    public StatusFoto Status { get; private set; }
    public int QuantidadeRostos { get; private set; }

    private Foto() { }

    public static Foto Criar(Guid eventoId, string nomeOriginal, string chaveOriginal, string tipoConteudo, long tamanhoBytes, DateTimeOffset agora)
    {
        if (tamanhoBytes <= 0)
            throw new RegraDeNegocioException("O arquivo está vazio.");

        return new Foto
        {
            EventoId = eventoId,
            NomeOriginal = Garantir.Texto(nomeOriginal, "Nome do arquivo", TamanhoMaximoNomeOriginal),
            ChaveOriginal = chaveOriginal,
            TipoConteudo = tipoConteudo,
            TamanhoBytes = tamanhoBytes,
            Status = StatusFoto.Pendente,
            CriadoEm = agora,
        };
    }

    public void DefinirDerivadas(string chaveMiniatura, string chaveMarcaDagua)
    {
        ChaveMiniatura = chaveMiniatura;
        ChaveMarcaDagua = chaveMarcaDagua;
    }

    public void IniciarProcessamento()
    {
        if (Status == StatusFoto.Indexada)
            throw new RegraDeNegocioException("A foto já foi indexada.");
        Status = StatusFoto.Processando;
    }

    public void ConcluirIndexacao(int quantidadeRostos)
    {
        if (Status != StatusFoto.Processando)
            throw new RegraDeNegocioException("A foto não está em processamento.");
        ArgumentOutOfRangeException.ThrowIfNegative(quantidadeRostos);
        QuantidadeRostos = quantidadeRostos;
        Status = StatusFoto.Indexada;
    }

    public void RegistrarFalha()
    {
        if (Status != StatusFoto.Indexada)
            Status = StatusFoto.Falhou;
    }
}
