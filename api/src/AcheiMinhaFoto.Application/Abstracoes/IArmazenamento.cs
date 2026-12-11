namespace AcheiMinhaFoto.Application.Abstracoes;

public enum Repositorio
{
    Originais,
    Miniaturas,
    MarcaDagua,
}

/// <summary>Armazenamento de arquivos. Nada é público: a leitura é sempre por URL assinada.</summary>
public interface IArmazenamento
{
    Task EnviarAsync(Repositorio repositorio, string chave, Stream conteudo, string tipoConteudo, CancellationToken ct);

    /// <exception cref="FileNotFoundException">O arquivo não existe.</exception>
    Task<byte[]> BaixarAsync(Repositorio repositorio, string chave, CancellationToken ct);

    /// <summary>Excluir um arquivo que não existe não é erro.</summary>
    Task ExcluirAsync(Repositorio repositorio, string chave, CancellationToken ct);

    /// <param name="nomeParaBaixar">Quando informado, o navegador baixa o arquivo com este nome.</param>
    string GerarUrlTemporaria(Repositorio repositorio, string chave, TimeSpan validade, string? nomeParaBaixar = null);
}
