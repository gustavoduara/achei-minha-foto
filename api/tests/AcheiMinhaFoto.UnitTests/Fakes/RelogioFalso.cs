namespace AcheiMinhaFoto.UnitTests.Fakes;

internal sealed class RelogioFalso : TimeProvider
{
    public DateTimeOffset Agora { get; set; } = new(2026, 12, 4, 12, 0, 0, TimeSpan.Zero);

    public override DateTimeOffset GetUtcNow() => Agora;
}
