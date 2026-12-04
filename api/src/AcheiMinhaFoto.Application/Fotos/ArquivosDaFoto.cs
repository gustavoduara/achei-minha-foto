using AcheiMinhaFoto.Application.Abstracoes;
using AcheiMinhaFoto.Domain.Fotos;

namespace AcheiMinhaFoto.Application.Fotos;

internal static class ArquivosDaFoto
{
    public static async Task ExcluirArquivosAsync(this IArmazenamento armazenamento, Foto foto, CancellationToken ct)
    {
        await armazenamento.ExcluirAsync(Repositorio.Originais, foto.ChaveOriginal, ct);
        await armazenamento.ExcluirAsync(Repositorio.Miniaturas, foto.ChaveMiniatura, ct);
        await armazenamento.ExcluirAsync(Repositorio.MarcaDagua, foto.ChaveMarcaDagua, ct);
    }
}
