using AcheiMinhaFoto.Application.Abstracoes;
using AcheiMinhaFoto.Application.Comum;
using AcheiMinhaFoto.Application.Fotos;
using AcheiMinhaFoto.Application.Indexacao;
using AcheiMinhaFoto.Domain.Eventos;

namespace AcheiMinhaFoto.Application.Lgpd;

/// <summary>
/// A busca do convidado. O evento sai do código de acesso e o consentimento precisa ser dele; o
/// <c>eventoId</c> que vai para a IA nunca vem do cliente. A selfie só existe em memória.
/// </summary>
public class BuscaPorSelfieService(
    IEventoRepository eventos,
    IFotoRepository fotos,
    IArmazenamento armazenamento,
    IServicoDeIa ia,
    ValidadorDeConsentimento validador)
{
    public async Task<BuscaResponse> BuscarAsync(string codigoAcesso, string? comprovante, SelfieRecebida selfie, CancellationToken ct)
    {
        var evento = await eventos.ObterPorCodigoAsync(CodigoAcesso.Normalizar(codigoAcesso), ct);
        // inexistente, rascunho, encerrado e com biometria apagada respondem igual: nada a ver aqui
        if (evento is not { AceitaBusca: true })
            throw new NaoEncontradoException("Evento não encontrado.");

        await validador.ValidarAsync(comprovante, evento.Id, exigirAtivo: true, ct);

        var bytes = await LerSelfieAsync(selfie, ct);
        var encontradas = await ia.BuscarAsync(evento.Id, bytes, ct);
        if (encontradas.Count == 0)
        {
            Metricas.BuscaAtendida(achou: false);
            return new BuscaResponse(0, []);
        }

        // a IA já filtra por evento; conferir aqui garante o isolamento mesmo se ela errar
        var doEvento = (await fotos.ListarIndexadasPorIdsAsync(evento.Id, encontradas.Select(f => f.FotoId).ToArray(), ct))
            .ToDictionary(f => f.Id);
        var resposta = encontradas
            .Where(e => doEvento.ContainsKey(e.FotoId))
            .Select(e => doEvento[e.FotoId])
            .Select(f => new FotoEncontradaResponse(
                f.Id,
                armazenamento.GerarUrlTemporaria(Repositorio.Miniaturas, f.ChaveMiniatura, FotoService.ValidadeDasUrls),
                armazenamento.GerarUrlTemporaria(Repositorio.MarcaDagua, f.ChaveMarcaDagua, FotoService.ValidadeDasUrls)))
            .ToArray();
        Metricas.BuscaAtendida(achou: resposta.Length > 0);
        return new BuscaResponse(resposta.Length, resposta);
    }

    internal static async Task<byte[]> LerSelfieAsync(SelfieRecebida selfie, CancellationToken ct)
    {
        if (selfie.Tamanho <= 0)
            throw new Domain.Comum.RegraDeNegocioException("A selfie está vazia.");
        if (selfie.Tamanho > LimitesDaSelfie.BytesMaximos)
            throw new Domain.Comum.RegraDeNegocioException($"A selfie passa de {LimitesDaSelfie.BytesMaximos / 1024 / 1024} MB.");

        await using var fluxo = selfie.Abrir();
        using var memoria = new MemoryStream((int)selfie.Tamanho);
        await fluxo.CopyToAsync(memoria, ct);
        return memoria.ToArray();
    }
}
