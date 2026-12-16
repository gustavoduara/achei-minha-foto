using AcheiMinhaFoto.Application.Indexacao;

namespace AcheiMinhaFoto.UnitTests.Fakes;

internal sealed class IaFalsa : IServicoDeIa
{
    public Queue<Exception> Falhas { get; } = new();
    public int RostosPorFoto { get; set; } = 2;
    public List<(Guid Evento, Guid Foto, int Bytes)> Indexadas { get; } = [];
    public List<(Guid Evento, Guid? Foto)> Exclusoes { get; } = [];
    public bool FalharAoExcluir { get; set; }

    /// <summary>Simula o que acontece no banco enquanto a IA ainda está processando.</summary>
    public Action? DuranteAIndexacao { get; set; }

    public Task<ResultadoDaIndexacao> IndexarAsync(Guid eventoId, Guid fotoId, byte[] imagem, string tipoConteudo, CancellationToken ct)
    {
        if (Falhas.TryDequeue(out var falha))
            throw falha;
        Indexadas.Add((eventoId, fotoId, imagem.Length));
        DuranteAIndexacao?.Invoke();
        return Task.FromResult(new ResultadoDaIndexacao(RostosPorFoto, RostosPorFoto));
    }

    public Task ExcluirFotoAsync(Guid eventoId, Guid fotoId, CancellationToken ct)
    {
        if (FalharAoExcluir)
            throw new FalhaTemporariaException("ia fora do ar");
        Exclusoes.Add((eventoId, fotoId));
        return Task.CompletedTask;
    }

    public int RostosDoEvento { get; set; } = 3;

    public Task<int> ExcluirEventoAsync(Guid eventoId, CancellationToken ct)
    {
        if (FalharAoExcluir)
            throw new FalhaTemporariaException("ia fora do ar");
        Exclusoes.Add((eventoId, null));
        return Task.FromResult(RostosDoEvento);
    }

    public List<FotoEncontrada> Encontradas { get; } = [];
    public List<(Guid Evento, int Bytes)> Buscas { get; } = [];
    public List<(Guid Evento, int Bytes)> ExclusoesDoTitular { get; } = [];
    public int RostosDoTitular { get; set; } = 2;
    public Exception? FalhaNaBusca { get; set; }

    public Task<IReadOnlyList<FotoEncontrada>> BuscarAsync(Guid eventoId, byte[] selfie, CancellationToken ct)
    {
        if (FalhaNaBusca is not null)
            throw FalhaNaBusca;
        Buscas.Add((eventoId, selfie.Length));
        return Task.FromResult<IReadOnlyList<FotoEncontrada>>([.. Encontradas]);
    }

    public Task<int> ExcluirRostosDoTitularAsync(Guid eventoId, byte[] selfie, CancellationToken ct)
    {
        if (FalhaNaBusca is not null)
            throw FalhaNaBusca;
        ExclusoesDoTitular.Add((eventoId, selfie.Length));
        return Task.FromResult(RostosDoTitular);
    }
}

internal sealed class FilaFalsa : IFilaDeIndexacao
{
    public List<MensagemDeIndexacao> Publicadas { get; } = [];
    public bool Fora { get; set; }

    public Task PublicarAsync(MensagemDeIndexacao mensagem, CancellationToken ct)
    {
        if (Fora)
            throw new InvalidOperationException("broker fora do ar");
        Publicadas.Add(mensagem);
        return Task.CompletedTask;
    }
}

internal sealed class NotificadorFalso : INotificadorDeProgresso
{
    public List<ProgressoDoEvento> Enviados { get; } = [];
    public bool Falhar { get; set; }

    public Task NotificarAsync(ProgressoDoEvento progresso, CancellationToken ct)
    {
        if (Falhar)
            throw new InvalidOperationException("hub fora do ar");
        Enviados.Add(progresso);
        return Task.CompletedTask;
    }
}
