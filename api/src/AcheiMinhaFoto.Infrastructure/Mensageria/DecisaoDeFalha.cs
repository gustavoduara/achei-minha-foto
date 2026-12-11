using AcheiMinhaFoto.Application.Indexacao;

namespace AcheiMinhaFoto.Infrastructure.Mensageria;

public enum AcaoAposFalha
{
    /// <summary>Guardar na fila de espera e tentar de novo depois.</summary>
    Esperar,

    /// <summary>Marcar a foto como falha e mandar a mensagem para a fila de mortas.</summary>
    Desistir,
}

public record DecisaoDeFalha(AcaoAposFalha Acao, TimeSpan? Espera, string Motivo)
{
    public static DecisaoDeFalha Decidir(Exception erro, int tentativa, PoliticaDeTentativas politica)
    {
        // repetir não conserta uma imagem inválida
        if (erro is FalhaPermanenteException)
            return new DecisaoDeFalha(AcaoAposFalha.Desistir, null, erro.Message);

        return politica.EsperaApos(tentativa) is { } espera
            ? new DecisaoDeFalha(AcaoAposFalha.Esperar, espera, erro.Message)
            : new DecisaoDeFalha(
                AcaoAposFalha.Desistir, null,
                $"Esgotadas as {politica.MaximoDeTentativas} tentativas: {erro.Message}");
    }
}
