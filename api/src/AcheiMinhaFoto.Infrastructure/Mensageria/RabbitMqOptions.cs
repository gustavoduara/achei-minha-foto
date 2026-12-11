using System.ComponentModel.DataAnnotations;
using AcheiMinhaFoto.Application.Indexacao;

namespace AcheiMinhaFoto.Infrastructure.Mensageria;

public class RabbitMqOptions
{
    public const string Secao = "RabbitMq";

    [Required]
    public string Host { get; set; } = "";

    [Range(1, 65535)]
    public int Porta { get; set; } = 5672;

    [Required]
    public string Usuario { get; set; } = "";

    [Required]
    public string Senha { get; set; } = "";

    public string VirtualHost { get; set; } = "/";

    /// <summary>Espera antes de cada retentativa, em segundos. O número de tentativas é este tamanho mais um.</summary>
    [MinLength(0)]
    public int[] EsperasEmSegundos { get; set; } = [5, 30, 120];

    /// <summary>Quantas fotos o consumidor processa ao mesmo tempo.</summary>
    [Range(1, 16)]
    public int Concorrencia { get; set; } = 2;

    /// <summary>De quanto em quanto tempo a varredura procura fotos paradas.</summary>
    [Range(1, 3600)]
    public int IntervaloDaVarreduraEmSegundos { get; set; } = 60;

    public PoliticaDeTentativas Politica() =>
        new(EsperasEmSegundos.Select(s => TimeSpan.FromSeconds(s)));
}
