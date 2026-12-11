using AcheiMinhaFoto.Application.Indexacao;

namespace AcheiMinhaFoto.UnitTests.Fakes;

internal sealed class IaFalsa : IServicoDeIa
{
    public Queue<Exception> Falhas { get; } = new();
    public int RostosPorFoto { get; set; } = 2;
    public List<(Guid Evento, Guid Foto, int Bytes)> Indexadas { get; } = [];
    public List<(Guid Evento, Guid? Foto)> Exclusoes { get; } = [];
    public bool FalharAoExcluir { get; set; }

    public Task<ResultadoDaIndexacao> IndexarAsync(Guid eventoId, Guid fotoId, byte[] imagem, string tipoConteudo, CancellationToken ct)
    {
        if (Falhas.TryDequeue(out var falha))
            throw falha;
        Indexadas.Add((eventoId, fotoId, imagem.Length));
        return Task.FromResult(new ResultadoDaIndexacao(RostosPorFoto, RostosPorFoto));
    }

    public Task ExcluirFotoAsync(Guid eventoId, Guid fotoId, CancellationToken ct)
    {
        if (FalharAoExcluir)
            throw new FalhaTemporariaException("ia fora do ar");
        Exclusoes.Add((eventoId, fotoId));
        return Task.CompletedTask;
    }

    public Task ExcluirEventoAsync(Guid eventoId, CancellationToken ct)
    {
        if (FalharAoExcluir)
            throw new FalhaTemporariaException("ia fora do ar");
        Exclusoes.Add((eventoId, null));
        return Task.CompletedTask;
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
