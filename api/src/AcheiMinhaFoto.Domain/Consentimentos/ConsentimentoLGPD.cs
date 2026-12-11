using System.Security.Cryptography;
using System.Text;
using AcheiMinhaFoto.Domain.Comum;

namespace AcheiMinhaFoto.Domain.Consentimentos;

/// <summary>Registro de que um convidado aceitou o tratamento da selfie para um evento.</summary>
public class ConsentimentoLGPD : Entidade
{
    public const int TamanhoMaximoVersao = 20;
    public const int TamanhoMaximoFinalidade = 500;
    public const int TamanhoDoHash = 64;

    public Guid EventoId { get; private set; }
    public string VersaoTermo { get; private set; } = null!;
    public string Finalidade { get; private set; } = null!;

    /// <summary>SHA-256 (hexadecimal) do segredo do comprovante; o segredo em si nunca é guardado.</summary>
    public string SegredoHash { get; private set; } = null!;

    public DateTimeOffset? RevogadoEm { get; private set; }
    public bool EstaAtivo => RevogadoEm is null;

    private ConsentimentoLGPD() { }

    public static ConsentimentoLGPD Registrar(Guid eventoId, string versaoTermo, string finalidade, string segredoHash, DateTimeOffset agora) => new()
    {
        EventoId = eventoId,
        VersaoTermo = Garantir.Texto(versaoTermo, "Versão do termo", TamanhoMaximoVersao),
        Finalidade = Garantir.Texto(finalidade, "Finalidade", TamanhoMaximoFinalidade),
        SegredoHash = ValidarHash(segredoHash),
        CriadoEm = agora,
    };

    /// <summary>Compara em tempo constante, para o tempo de resposta não revelar o quanto o segredo acertou.</summary>
    public bool ConfereCom(string segredoHash) =>
        CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(SegredoHash), Encoding.ASCII.GetBytes(segredoHash ?? ""));

    private static string ValidarHash(string hash)
    {
        if (hash is not { Length: TamanhoDoHash } || !hash.All(char.IsAsciiHexDigitLower))
            throw new RegraDeNegocioException("O comprovante do consentimento é inválido.");
        return hash;
    }

    public void Revogar(DateTimeOffset agora) => RevogadoEm ??= agora;
}
