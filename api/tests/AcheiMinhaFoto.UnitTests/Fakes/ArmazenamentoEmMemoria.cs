using AcheiMinhaFoto.Application.Abstracoes;
using AcheiMinhaFoto.Domain.Comum;

namespace AcheiMinhaFoto.UnitTests.Fakes;

internal sealed class ArmazenamentoEmMemoria : IArmazenamento
{
    public HashSet<(Repositorio, string)> Arquivos { get; } = [];
    public Dictionary<(Repositorio, string), byte[]> Conteudos { get; } = [];

    public Task EnviarAsync(Repositorio repositorio, string chave, Stream conteudo, string tipoConteudo, CancellationToken ct)
    {
        Arquivos.Add((repositorio, chave));
        using var memoria = new MemoryStream();
        conteudo.CopyTo(memoria);
        Conteudos[(repositorio, chave)] = memoria.ToArray();
        return Task.CompletedTask;
    }

    public Task<byte[]> BaixarAsync(Repositorio repositorio, string chave, CancellationToken ct) =>
        Conteudos.TryGetValue((repositorio, chave), out var bytes)
            ? Task.FromResult(bytes)
            : throw new FileNotFoundException(chave);

    public Task ExcluirAsync(Repositorio repositorio, string chave, CancellationToken ct)
    {
        Arquivos.Remove((repositorio, chave));
        Conteudos.Remove((repositorio, chave));
        return Task.CompletedTask;
    }

    public string GerarUrlTemporaria(Repositorio repositorio, string chave, TimeSpan validade, string? nomeParaBaixar = null) =>
        $"memoria://{repositorio}/{chave}";
}

/// <summary>Aceita qualquer conteúdo, menos o que começa com zero.</summary>
internal sealed class ProcessadorFalso : IProcessadorDeImagem
{
    public Task<ImagemProcessada> ProcessarAsync(byte[] original, CancellationToken ct) =>
        original[0] == 0
            ? throw new RegraDeNegocioException("Conteúdo inválido.")
            : Task.FromResult(new ImagemProcessada("image/jpeg", "jpg", [1], [2]));
}
