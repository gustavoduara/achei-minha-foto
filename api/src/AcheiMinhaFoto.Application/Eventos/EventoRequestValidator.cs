using AcheiMinhaFoto.Domain.Eventos;
using FluentValidation;

namespace AcheiMinhaFoto.Application.Eventos;

public class EventoRequestValidator : AbstractValidator<EventoRequest>
{
    public EventoRequestValidator()
    {
        RuleFor(x => x.Nome).NotEmpty().MaximumLength(Evento.TamanhoMaximoNome);
        RuleFor(x => x.Data).NotEmpty();
        RuleFor(x => x.PrecoPorFoto).GreaterThan(0).LessThanOrEqualTo(Evento.PrecoMaximo).PrecisionScale(10, 2, true);
        RuleFor(x => x.Local).MaximumLength(Evento.TamanhoMaximoLocal);
        RuleFor(x => x.Descricao).MaximumLength(Evento.TamanhoMaximoDescricao);
        RuleFor(x => x.DiasRetencao).InclusiveBetween(1, Evento.RetencaoMaximaDias);
    }
}
