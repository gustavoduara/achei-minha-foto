using System.ComponentModel.DataAnnotations;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;

namespace AcheiMinhaFoto.Infrastructure.Pagamentos;

public enum ProvedorDePagamento
{
    Simulado,
    MercadoPago,
}

public sealed class PagamentoOptions
{
    public const string Secao = "Pagamento";

    public ProvedorDePagamento Provedor { get; set; } = ProvedorDePagamento.Simulado;

    /// <summary>Assina os webhooks do provedor simulado; o do Mercado Pago tem o segredo próprio.</summary>
    public string SegredoDoWebhook { get; set; } = "";

    /// <summary>A API se recusa a subir em produção com o provedor simulado, a menos que isto seja ligado de propósito.</summary>
    public bool PermitirSimuladoEmProducao { get; set; }
}

public sealed class MercadoPagoOptions
{
    public const string Secao = "MercadoPago";

    [Required, MinLength(10)]
    public string TokenDeAcesso { get; set; } = "";

    /// <summary>A chave de assinatura do webhook, em "Suas integrações > Webhooks" no painel do Mercado Pago.</summary>
    [Required, MinLength(16)]
    public string SegredoDoWebhook { get; set; } = "";

    /// <summary>Endereço público que o Mercado Pago chama (precisa ser alcançável pela internet).</summary>
    [Required, Url]
    public string UrlDeNotificacao { get; set; } = "";

    [Required, Url]
    public string UrlBase { get; set; } = "https://api.mercadopago.com";
}

/// <summary>Cada provedor exige as suas configurações; sem elas a API nem sobe, em vez de falhar na primeira compra.</summary>
internal sealed class ValidadorDeOpcoesDePagamento(IConfiguration configuracao) : IValidateOptions<PagamentoOptions>
{
    public const int TamanhoMinimoDoSegredo = 32;

    public ValidateOptionsResult Validate(string? nome, PagamentoOptions opcoes)
    {
        if (opcoes.Provedor == ProvedorDePagamento.Simulado)
        {
            return opcoes.SegredoDoWebhook.Length >= TamanhoMinimoDoSegredo
                ? ValidateOptionsResult.Success
                : ValidateOptionsResult.Fail($"Pagamento:SegredoDoWebhook precisa ter pelo menos {TamanhoMinimoDoSegredo} caracteres.");
        }

        var mp = configuracao.GetSection(MercadoPagoOptions.Secao).Get<MercadoPagoOptions>() ?? new MercadoPagoOptions();
        var erros = new List<ValidationResult>();
        return Validator.TryValidateObject(mp, new ValidationContext(mp), erros, validateAllProperties: true)
            ? ValidateOptionsResult.Success
            : ValidateOptionsResult.Fail(erros.Select(e => $"MercadoPago: {e.ErrorMessage}"));
    }
}
