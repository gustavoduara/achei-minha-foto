using AcheiMinhaFoto.Domain.Comum;

namespace AcheiMinhaFoto.Domain.Fotos;

public class Foto : Entidade
{
    public const int TamanhoMaximoNomeOriginal = 255;
    public const int TamanhoMaximoMotivoDaFalha = 500;

    public Guid EventoId { get; private set; }
    public string NomeOriginal { get; private set; } = null!;
    public string ChaveOriginal { get; private set; } = null!;
    public string ChaveMiniatura { get; private set; } = null!;
    public string ChaveMarcaDagua { get; private set; } = null!;
    public string TipoConteudo { get; private set; } = null!;
    public long TamanhoBytes { get; private set; }
    public StatusFoto Status { get; private set; }
    public int QuantidadeRostos { get; private set; }

    /// <summary>Quando o estado mudou pela última vez; a varredura usa isto para achar fotos paradas.</summary>
    public DateTimeOffset StatusAlteradoEm { get; private set; }

    public string? MotivoDaFalha { get; private set; }

    private Foto() { }

    /// <summary>As chaves de armazenamento saem do identificador, nunca do nome enviado pelo usuário.</summary>
    public static Foto Criar(Guid eventoId, string nomeOriginal, string extensao, string tipoConteudo, long tamanhoBytes, DateTimeOffset agora)
    {
        if (tamanhoBytes <= 0)
            throw new RegraDeNegocioException("O arquivo está vazio.");

        var foto = new Foto
        {
            EventoId = eventoId,
            NomeOriginal = Garantir.Texto(nomeOriginal, "Nome do arquivo", TamanhoMaximoNomeOriginal),
            TipoConteudo = tipoConteudo,
            TamanhoBytes = tamanhoBytes,
            Status = StatusFoto.Pendente,
            CriadoEm = agora,
            StatusAlteradoEm = agora,
        };
        var prefixo = $"eventos/{eventoId:N}/{foto.Id:N}";
        foto.ChaveOriginal = $"{prefixo}.{extensao}";
        foto.ChaveMiniatura = $"{prefixo}.jpg";
        foto.ChaveMarcaDagua = $"{prefixo}.jpg";
        return foto;
    }

    /// <summary>Pode ser chamado de novo em caso de nova tentativa; só uma foto já indexada é recusada.</summary>
    public void IniciarProcessamento(DateTimeOffset agora)
    {
        if (Status == StatusFoto.Indexada)
            throw new RegraDeNegocioException("A foto já foi indexada.");
        MudarPara(StatusFoto.Processando, agora);
    }

    public void ConcluirIndexacao(int quantidadeRostos, DateTimeOffset agora)
    {
        if (Status != StatusFoto.Processando)
            throw new RegraDeNegocioException("A foto não está em processamento.");
        ArgumentOutOfRangeException.ThrowIfNegative(quantidadeRostos);
        QuantidadeRostos = quantidadeRostos;
        MotivoDaFalha = null;
        MudarPara(StatusFoto.Indexada, agora);
    }

    /// <summary>Uma foto já indexada não volta a falhar: o resultado bom vale mais que o erro tardio.</summary>
    public void RegistrarFalha(string motivo, DateTimeOffset agora)
    {
        if (Status == StatusFoto.Indexada)
            return;
        var limpo = string.IsNullOrWhiteSpace(motivo) ? "Falha sem detalhes." : motivo.Trim();
        MotivoDaFalha = limpo.Length > TamanhoMaximoMotivoDaFalha ? limpo[..TamanhoMaximoMotivoDaFalha] : limpo;
        MudarPara(StatusFoto.Falhou, agora);
    }

    /// <summary>Volta uma foto que falhou para a fila de processamento.</summary>
    public void Reenfileirar(DateTimeOffset agora)
    {
        if (Status != StatusFoto.Falhou)
            throw new RegraDeNegocioException("Só é possível reprocessar uma foto que falhou.");
        MotivoDaFalha = null;
        MudarPara(StatusFoto.Pendente, agora);
    }

    /// <summary>
    /// Registra que a foto foi colocada na fila de novo, sem mudar o estado, para a varredura
    /// não republicar a mesma foto a cada passada.
    /// </summary>
    public void RenovarEspera(DateTimeOffset agora)
    {
        if (Status is not (StatusFoto.Pendente or StatusFoto.Processando))
            throw new RegraDeNegocioException("Só uma foto pendente ou em processamento aguarda na fila.");
        StatusAlteradoEm = agora;
    }

    private void MudarPara(StatusFoto novo, DateTimeOffset agora)
    {
        Status = novo;
        StatusAlteradoEm = agora;
    }
}
