using FluentValidation;
using Microsoft.AspNetCore.Mvc.Filters;

namespace AcheiMinhaFoto.Api.Erros;

/// <summary>Roda o validador de cada argumento antes de a ação ser executada.</summary>
internal sealed class ValidacaoFilter(IServiceProvider servicos) : IAsyncActionFilter
{
    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        foreach (var argumento in context.ActionArguments.Values.OfType<object>())
        {
            var tipo = typeof(IValidator<>).MakeGenericType(argumento.GetType());
            if (servicos.GetService(tipo) is IValidator validador)
            {
                var resultado = await validador.ValidateAsync(new ValidationContext<object>(argumento), context.HttpContext.RequestAborted);
                if (!resultado.IsValid)
                    throw new ValidationException(resultado.Errors);
            }
        }

        await next();
    }
}
