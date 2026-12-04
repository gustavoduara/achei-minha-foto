using AcheiMinhaFoto.Domain.Fotos;

namespace AcheiMinhaFoto.Application.Fotos;

public static class NomeDeArquivo
{
    /// <summary>
    /// Remove caminhos e caracteres de controle. O resultado serve apenas para exibição:
    /// o armazenamento usa o identificador da foto.
    /// </summary>
    public static string Limpar(string nome)
    {
        var semCaminho = nome[(nome.LastIndexOfAny(['/', '\\']) + 1)..];
        var limpo = new string([.. semCaminho.Where(c => !char.IsControl(c))]).Trim();
        if (limpo.Length == 0)
            return "sem-nome";
        return limpo.Length <= Foto.TamanhoMaximoNomeOriginal ? limpo : limpo[^Foto.TamanhoMaximoNomeOriginal..];
    }
}
