using System.ComponentModel.DataAnnotations;

namespace AcheiMinhaFoto.Infrastructure.Ia;

public class IaOptions
{
    public const string Secao = "Ia";

    [Required, Url]
    public string Url { get; set; } = "";

    /// <summary>Chave compartilhada com o serviço de IA (cabeçalho X-Api-Key).</summary>
    [Required, MinLength(32)]
    public string ChaveApi { get; set; } = "";

    /// <summary>Indexar uma foto grande em CPU pode demorar; passado o prazo, vale tentar de novo.</summary>
    [Range(5, 600)]
    public int TempoLimiteEmSegundos { get; set; } = 60;
}
