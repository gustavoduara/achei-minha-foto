namespace AcheiMinhaFoto.Application.Indexacao;

/// <summary>Quantas vezes tentar e quanto esperar entre as tentativas.</summary>
public sealed class PoliticaDeTentativas
{
    public static readonly PoliticaDeTentativas Padrao = new([
        TimeSpan.FromSeconds(5),
        TimeSpan.FromSeconds(30),
        TimeSpan.FromMinutes(2),
    ]);

    private readonly TimeSpan[] _esperas;

    public PoliticaDeTentativas(IEnumerable<TimeSpan> esperas)
    {
        _esperas = [.. esperas];
        if (_esperas.Any(e => e <= TimeSpan.Zero))
            throw new ArgumentException("As esperas precisam ser positivas.", nameof(esperas));
        if (_esperas.Zip(_esperas.Skip(1)).Any(par => par.Second < par.First))
            throw new ArgumentException("As esperas não podem diminuir.", nameof(esperas));
    }

    public IReadOnlyList<TimeSpan> Esperas => _esperas;

    public int MaximoDeTentativas => _esperas.Length + 1;

    /// <summary>Espera antes da próxima tentativa; null quando as tentativas acabaram.</summary>
    public TimeSpan? EsperaApos(int tentativaQueFalhou) =>
        tentativaQueFalhou >= 1 && tentativaQueFalhou <= _esperas.Length ? _esperas[tentativaQueFalhou - 1] : null;
}
