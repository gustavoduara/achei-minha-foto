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

    public static readonly int[] EsperasPadrao = [5, 30, 120];

    /// <summary>
    /// Espera antes de cada retentativa, em segundos; o número de tentativas é este tamanho mais um.
    /// Fica nulo por padrão porque o binder de configuração soma arrays ao valor inicial em vez de trocá-lo.
    /// </summary>
    public int[]? EsperasEmSegundos { get; set; }

    public int[] Esperas => EsperasEmSegundos ?? EsperasPadrao;

    /// <summary>Quantas fotos o consumidor processa ao mesmo tempo.</summary>
    [Range(1, 16)]
    public int Concorrencia { get; set; } = 2;

    /// <summary>De quanto em quanto tempo a varredura procura fotos paradas.</summary>
    [Range(1, 3600)]
    public int IntervaloDaVarreduraEmSegundos { get; set; } = 60;

    public PoliticaDeTentativas Politica() =>
        new(Esperas.Select(s => TimeSpan.FromSeconds(s)));
}
