using AcheiMinhaFoto.Application.Comum;
using AcheiMinhaFoto.Application.Indexacao;
using AcheiMinhaFoto.Domain.Comum;
using FluentValidation;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AcheiMinhaFoto.Api.Erros;

/// <summary>Converte exceções conhecidas em ProblemDetails (RFC 9457).</summary>
internal sealed class TratadorDeExcecoes(IProblemDetailsService problemas, ILogger<TratadorDeExcecoes> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext context, Exception exception, CancellationToken ct)
    {
        var problema = exception switch
        {
            ValidationException validacao => new ValidationProblemDetails(validacao.Errors
                .GroupBy(e => e.PropertyName)
                .ToDictionary(g => g.Key, g => g.Select(e => e.ErrorMessage).ToArray()))
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "Há campos inválidos.",
            },
            RegraDeNegocioException => Criar(StatusCodes.Status422UnprocessableEntity, exception.Message),
            AcessoNegadoException => Criar(StatusCodes.Status403Forbidden, exception.Message),
            // a IA caiu ou está ocupada: nada a corrigir no pedido, só tentar de novo
            FalhaTemporariaException => Criar(StatusCodes.Status503ServiceUnavailable, "O reconhecimento de rostos está indisponível agora. Tente novamente em instantes."),
            ServicoIndisponivelException => Criar(StatusCodes.Status503ServiceUnavailable, exception.Message),
            NaoAutorizadoException => Criar(StatusCodes.Status401Unauthorized, exception.Message),
            NaoEncontradoException => Criar(StatusCodes.Status404NotFound, exception.Message),
            ConflitoException => Criar(StatusCodes.Status409Conflict, exception.Message),
            DbUpdateConcurrencyException => Criar(StatusCodes.Status409Conflict, "O registro mudou enquanto era alterado. Tente novamente."),
            // corpo grande demais ou mal formado: o erro é de quem chamou
            BadHttpRequestException ruim => Criar(ruim.StatusCode, "A requisição é inválida ou grande demais."),
            _ => null,
        };

        if (problema is null)
        {
            // o detalhe fica só no log, para não expor o funcionamento interno
            logger.LogError(exception, "Erro não tratado em {Caminho}", context.Request.Path);
            problema = Criar(StatusCodes.Status500InternalServerError, "Ocorreu um erro inesperado.");
        }

        context.Response.StatusCode = problema.Status!.Value;
        return await problemas.TryWriteAsync(new ProblemDetailsContext { HttpContext = context, ProblemDetails = problema });
    }

    private static ProblemDetails Criar(int status, string titulo) => new() { Status = status, Title = titulo };
}
