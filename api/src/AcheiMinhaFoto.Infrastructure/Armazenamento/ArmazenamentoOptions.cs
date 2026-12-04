using System.ComponentModel.DataAnnotations;
using AcheiMinhaFoto.Application.Abstracoes;

namespace AcheiMinhaFoto.Infrastructure.Armazenamento;

public class ArmazenamentoOptions
{
    public const string Secao = "Armazenamento";

    /// <summary>Endereço usado pela API para enviar e excluir.</summary>
    [Required, Url]
    public string Endpoint { get; set; } = "";

    /// <summary>
    /// Endereço que o navegador enxerga, usado nas URLs assinadas. Dentro do Docker
    /// é diferente do endpoint interno. Se vazio, vale o mesmo endpoint.
    /// </summary>
    public string? EndpointPublico { get; set; }

    [Required]
    public string ChaveDeAcesso { get; set; } = "";

    [Required]
    public string ChaveSecreta { get; set; } = "";

    public string BucketOriginais { get; set; } = "originais";
    public string BucketMiniaturas { get; set; } = "miniaturas";
    public string BucketMarcaDagua { get; set; } = "marca-dagua";

    public string NomeDoBucket(Repositorio repositorio) => repositorio switch
    {
        Repositorio.Originais => BucketOriginais,
        Repositorio.Miniaturas => BucketMiniaturas,
        Repositorio.MarcaDagua => BucketMarcaDagua,
        _ => throw new ArgumentOutOfRangeException(nameof(repositorio)),
    };
}
