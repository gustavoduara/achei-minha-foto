namespace AcheiMinhaFoto.Domain.Eventos;

/// <summary>Campos que o fotógrafo informa ao criar ou editar um evento.</summary>
public record DadosEvento(
    string Nome,
    DateOnly Data,
    decimal PrecoPorFoto,
    string? Local = null,
    string? Descricao = null,
    int DiasRetencao = Evento.RetencaoPadraoDias);
