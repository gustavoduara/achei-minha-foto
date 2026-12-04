using System.ComponentModel.DataAnnotations;

namespace AcheiMinhaFoto.Infrastructure.Seguranca;

public class JwtOptions
{
    public const string Secao = "Jwt";

    [Required]
    public string Emissor { get; set; } = "achei-minha-foto";

    [Required]
    public string Audiencia { get; set; } = "achei-minha-foto";

    /// <summary>Segredo do HMAC. Vem de variável de ambiente, nunca do repositório.</summary>
    [Required, MinLength(32)]
    public string Chave { get; set; } = "";

    [Range(1, 60)]
    public int MinutosDeAcesso { get; set; } = 15;

    [Range(1, 90)]
    public int DiasDeRefresh { get; set; } = 7;
}
