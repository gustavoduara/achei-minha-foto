using System.Collections.Concurrent;
using AcheiMinhaFoto.Application.Comum;
using AcheiMinhaFoto.Application.Indexacao;

namespace AcheiMinhaFoto.IntegrationTests;

/// <summary>
/// Substitui o serviço de IA nos testes. Falhas são configuradas por evento, para que testes de
/// fotos diferentes não interfiram uns nos outros enquanto o consumidor roda em segundo plano.
/// </summary>
public sealed class IaDeTeste : IServicoDeIa
{
    private readonly ConcurrentDictionary<Guid, int> _falhasTemporarias = new();
    private readonly ConcurrentDictionary<Guid, bool> _foraDoAr = new();
    private readonly ConcurrentDictionary<Guid, bool> _recusando = new();
    private readonly ConcurrentDictionary<Guid, int> _chamadasPorFoto = new();
    private readonly ConcurrentDictionary<Guid, byte> _eventosApagados = new();
    private readonly ConcurrentDictionary<Guid, byte> _fotosApagadas = new();

    private readonly ConcurrentDictionary<Guid, ConcurrentQueue<string?>> _correlacoes = new();

    public int RostosPorFoto { get; set; } = 2;

    /// <summary>Faz o serviço parecer indisponível para a verificação de saúde.</summary>
    public bool SaudeForaDoAr { get; set; }

    /// <summary>O identificador da operação visto em cada chamada de indexação da foto, na ordem.</summary>
    public IReadOnlyList<string?> Correlacoes(Guid fotoId) => _correlacoes.TryGetValue(fotoId, out var vistas) ? [.. vistas] : [];

    /// <summary>As próximas N chamadas do evento falham de forma temporária; depois volta ao normal.</summary>
    public void FalharTemporariamente(Guid eventoId, int vezes) => _falhasTemporarias[eventoId] = vezes;

    public void ForaDoAr(Guid eventoId, bool fora) => _foraDoAr[eventoId] = fora;

    public void RecusarImagens(Guid eventoId, bool recusar) => _recusando[eventoId] = recusar;

    public int Chamadas(Guid fotoId) => _chamadasPorFoto.GetValueOrDefault(fotoId);

    public bool EventoApagado(Guid eventoId) => _eventosApagados.ContainsKey(eventoId);

    public bool FotoApagada(Guid fotoId) => _fotosApagadas.ContainsKey(fotoId);

    public Task<ResultadoDaIndexacao> IndexarAsync(Guid eventoId, Guid fotoId, byte[] imagem, string tipoConteudo, CancellationToken ct)
    {
        _chamadasPorFoto.AddOrUpdate(fotoId, 1, (_, n) => n + 1);
        _correlacoes.GetOrAdd(fotoId, _ => new ConcurrentQueue<string?>()).Enqueue(Correlacao.Atual);

        if (_recusando.GetValueOrDefault(eventoId))
            throw new FalhaPermanenteException("O arquivo não é uma imagem válida.");
        if (_foraDoAr.GetValueOrDefault(eventoId))
            throw new FalhaTemporariaException("O serviço de IA está fora do ar.");
        if (_falhasTemporarias.TryGetValue(eventoId, out var restantes) && restantes > 0)
        {
            _falhasTemporarias[eventoId] = restantes - 1;
            throw new FalhaTemporariaException("O serviço de IA falhou.");
        }

        return Task.FromResult(new ResultadoDaIndexacao(RostosPorFoto, RostosPorFoto));
    }

    public Task ExcluirFotoAsync(Guid eventoId, Guid fotoId, CancellationToken ct)
    {
        _fotosApagadas[fotoId] = 0;
        return Task.CompletedTask;
    }

    public Task<int> ExcluirEventoAsync(Guid eventoId, CancellationToken ct)
    {
        _eventosApagados[eventoId] = 0;
        return Task.FromResult(_rostosPorEvento.GetValueOrDefault(eventoId));
    }

    private readonly ConcurrentDictionary<Guid, int> _rostosPorEvento = new();

    /// <summary>Fotos que a busca devolve para o evento, na ordem; o teste decide quem "parece" com a selfie.</summary>
    public ConcurrentDictionary<Guid, List<FotoEncontrada>> Encontradas { get; } = new();

    public int RostosDoTitular { get; set; } = 1;
    public ConcurrentBag<(Guid Evento, int Bytes)> Buscas { get; } = [];
    public ConcurrentBag<(Guid Evento, int Bytes)> ExclusoesDoTitular { get; } = [];

    public void DefinirRostosDoEvento(Guid eventoId, int rostos) => _rostosPorEvento[eventoId] = rostos;

    /// <summary>Faz a busca e a exclusão do titular do evento falharem com este erro.</summary>
    public ConcurrentDictionary<Guid, Exception> FalhasNaSelfie { get; } = new();

    public Task<IReadOnlyList<FotoEncontrada>> BuscarAsync(Guid eventoId, byte[] selfie, CancellationToken ct)
    {
        if (FalhasNaSelfie.TryGetValue(eventoId, out var falha))
            throw falha;
        Buscas.Add((eventoId, selfie.Length));
        return Task.FromResult<IReadOnlyList<FotoEncontrada>>(Encontradas.TryGetValue(eventoId, out var lista) ? [.. lista] : []);
    }

    public Task<int> ExcluirRostosDoTitularAsync(Guid eventoId, byte[] selfie, CancellationToken ct)
    {
        if (FalhasNaSelfie.TryGetValue(eventoId, out var falha))
            throw falha;
        ExclusoesDoTitular.Add((eventoId, selfie.Length));
        return Task.FromResult(RostosDoTitular);
    }
}

internal sealed class SaudeDaIaDeTeste(IaDeTeste ia) : HttpMessageHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
        Task.FromResult(new HttpResponseMessage(ia.SaudeForaDoAr ? System.Net.HttpStatusCode.ServiceUnavailable : System.Net.HttpStatusCode.OK));
}
