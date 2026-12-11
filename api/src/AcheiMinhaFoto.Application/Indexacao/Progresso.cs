using AcheiMinhaFoto.Domain.Fotos;

namespace AcheiMinhaFoto.Application.Indexacao;

public static class Progresso
{
    public static ProgressoDoEvento De(Foto foto, IReadOnlyDictionary<StatusFoto, int> contagem)
    {
        int Quantos(StatusFoto status) => contagem.GetValueOrDefault(status);

        return new ProgressoDoEvento(
            new FotoAtualizada(foto.EventoId, foto.Id, foto.Status, foto.QuantidadeRostos, foto.MotivoDaFalha),
            new ResumoDoEvento(
                foto.EventoId,
                contagem.Values.Sum(),
                Quantos(StatusFoto.Pendente),
                Quantos(StatusFoto.Processando),
                Quantos(StatusFoto.Indexada),
                Quantos(StatusFoto.Falhou)));
    }
}
