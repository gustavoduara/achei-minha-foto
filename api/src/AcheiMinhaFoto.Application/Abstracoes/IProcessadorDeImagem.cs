namespace AcheiMinhaFoto.Application.Abstracoes;

/// <param name="TipoConteudo">Tipo detectado no conteúdo, não o informado pelo cliente.</param>
/// <param name="Miniatura">JPEG pequeno, com marca d'água e sem metadados.</param>
/// <param name="MarcaDagua">JPEG de visualização, com marca d'água e sem metadados.</param>
public record ImagemProcessada(string TipoConteudo, string Extensao, byte[] Miniatura, byte[] MarcaDagua);

public interface IProcessadorDeImagem
{
    /// <exception cref="Domain.Comum.RegraDeNegocioException">O conteúdo não é uma imagem aceita.</exception>
    Task<ImagemProcessada> ProcessarAsync(byte[] original, CancellationToken ct);
}
