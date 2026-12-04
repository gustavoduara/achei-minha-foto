using AcheiMinhaFoto.Domain.Eventos;

namespace AcheiMinhaFoto.Application.Eventos;

public record EventoRequest(
    string Nome,
    DateOnly Data,
    decimal PrecoPorFoto,
    string? Local = null,
    string? Descricao = null,
    int DiasRetencao = Evento.RetencaoPadraoDias)
{
    public DadosEvento ParaDados() => new(Nome, Data, PrecoPorFoto, Local, Descricao, DiasRetencao);
}

public record EventoResponse(
    Guid Id,
    string Nome,
    DateOnly Data,
    decimal PrecoPorFoto,
    string? Local,
    string? Descricao,
    int DiasRetencao,
    string CodigoAcesso,
    StatusEvento Status,
    DateTimeOffset CriadoEm)
{
    public static EventoResponse De(Evento e) => new(
        e.Id, e.Nome, e.Data, e.PrecoPorFoto, e.Local, e.Descricao, e.DiasRetencao, e.CodigoAcesso, e.Status, e.CriadoEm);
}

/// <summary>Quem está fazendo a operação.</summary>
public record Solicitante(Guid UsuarioId, bool EhAdmin);
