using AcheiMinhaFoto.Application.Abstracoes;
using AcheiMinhaFoto.Application.Comum;
using AcheiMinhaFoto.Application.Eventos;
using AcheiMinhaFoto.Application.Indexacao;
using AcheiMinhaFoto.Domain.Comum;
using AcheiMinhaFoto.Domain.Fotos;
using Microsoft.Extensions.Logging;

namespace AcheiMinhaFoto.Application.Fotos;

public class FotoService(
    IEventoRepository eventos,
    IFotoRepository fotos,
    IUnidadeDeTrabalho unidade,
    IArmazenamento armazenamento,
    IProcessadorDeImagem processador,
    IFilaDeIndexacao fila,
    IServicoDeIa ia,
    TimeProvider relogio,
    ILogger<FotoService> log)
{
    public static readonly TimeSpan ValidadeDasUrls = TimeSpan.FromMinutes(10);
    public const int TamanhoMaximoDaPagina = 100;

    public async Task<EnvioResponse> EnviarAsync(
        Guid eventoId, IReadOnlyList<ArquivoRecebido> arquivos, Solicitante quem, CancellationToken ct)
    {
        var evento = await eventos.ObterDoSolicitanteAsync(eventoId, quem, ct);
        evento.GarantirQueAceitaFotos();
        if (arquivos.Count == 0)
            throw new RegraDeNegocioException("Envie pelo menos um arquivo.");
        if (arquivos.Count > LimitesDeUpload.ArquivosPorLote)
            throw new RegraDeNegocioException($"Envie no máximo {LimitesDeUpload.ArquivosPorLote} arquivos por vez.");

        var aceitas = new List<FotoResponse>();
        var recusadas = new List<ArquivoRecusado>();
        foreach (var arquivo in arquivos)
        {
            var nome = NomeDeArquivo.Limpar(arquivo.Nome);
            try
            {
                aceitas.Add(Responder(await GuardarAsync(evento.Id, nome, arquivo, ct)));
            }
            catch (RegraDeNegocioException recusa)
            {
                recusadas.Add(new ArquivoRecusado(nome, recusa.Message));
            }
        }

        return new EnvioResponse(aceitas, recusadas);
    }

    public async Task<Pagina<FotoResponse>> ListarAsync(
        Guid eventoId, int pagina, int tamanho, Solicitante quem, CancellationToken ct)
    {
        await eventos.ObterDoSolicitanteAsync(eventoId, quem, ct);
        var resultado = await fotos.ListarAsync(
            eventoId, Math.Clamp(pagina, 1, 10_000), Math.Clamp(tamanho, 1, TamanhoMaximoDaPagina), ct);

        return new Pagina<FotoResponse>(
            [.. resultado.Itens.Select(Responder)], resultado.Numero, resultado.Tamanho, resultado.Total);
    }

    public async Task<UrlTemporariaResponse> ObterUrlDoOriginalAsync(
        Guid eventoId, Guid fotoId, Solicitante quem, CancellationToken ct)
    {
        var foto = await BuscarAsync(eventoId, fotoId, quem, ct);
        var extensao = Path.GetExtension(foto.ChaveOriginal);
        var url = armazenamento.GerarUrlTemporaria(
            Repositorio.Originais, foto.ChaveOriginal, ValidadeDasUrls, $"{foto.Id:N}{extensao}");

        return new UrlTemporariaResponse(url, relogio.GetUtcNow().Add(ValidadeDasUrls));
    }

    public async Task ExcluirAsync(Guid eventoId, Guid fotoId, Solicitante quem, CancellationToken ct)
    {
        var foto = await BuscarAsync(eventoId, fotoId, quem, ct);
        if (await fotos.EstaEmPedidoAsync(foto.Id, ct))
            throw new ConflitoException("A foto faz parte de um pedido e não pode ser excluída.");

        // o registro sai por último: se os rostos ou os arquivos falharem, o fotógrafo repete a exclusão
        await ia.ExcluirFotoAsync(foto.EventoId, foto.Id, ct);
        await armazenamento.ExcluirArquivosAsync(foto, ct);
        await fotos.RemoverPedidosCanceladosAsync(foto.Id, ct);
        fotos.Remover(foto);
        await unidade.SalvarAsync(ct);
        await ExcluirRostosAsync(foto, ct);
    }

    private async Task<Foto> GuardarAsync(Guid eventoId, string nome, ArquivoRecebido arquivo, CancellationToken ct)
    {
        // o tamanho é conferido antes de ler o arquivo para a memória
        if (arquivo.Tamanho <= 0)
            throw new RegraDeNegocioException("O arquivo está vazio.");
        if (arquivo.Tamanho > LimitesDeUpload.BytesPorArquivo)
            throw new RegraDeNegocioException($"O arquivo passa de {LimitesDeUpload.BytesPorArquivo / 1024 / 1024} MB.");

        var original = await LerAsync(arquivo, ct);
        var imagem = await processador.ProcessarAsync(original, ct);
        var foto = Foto.Criar(eventoId, nome, imagem.Extensao, imagem.TipoConteudo, original.Length, relogio.GetUtcNow());

        try
        {
            await EnviarAsync(Repositorio.Originais, foto.ChaveOriginal, original, foto.TipoConteudo, ct);
            await EnviarAsync(Repositorio.Miniaturas, foto.ChaveMiniatura, imagem.Miniatura, "image/jpeg", ct);
            await EnviarAsync(Repositorio.MarcaDagua, foto.ChaveMarcaDagua, imagem.MarcaDagua, "image/jpeg", ct);
            fotos.Adicionar(foto);
            await unidade.SalvarAsync(ct);
        }
        catch
        {
            // não deixa arquivos sem registro; usa outro token porque o da requisição pode estar cancelado
            await armazenamento.ExcluirArquivosAsync(foto, CancellationToken.None);
            throw;
        }

        await PublicarParaIndexacaoAsync(foto, ct);
        return foto;
    }

    private async Task PublicarParaIndexacaoAsync(Foto foto, CancellationToken ct)
    {
        try
        {
            await fila.PublicarAsync(new MensagemDeIndexacao(foto.Id, foto.EventoId), ct);
        }
        catch (Exception erro) when (erro is not OperationCanceledException)
        {
            // a foto já está salva como pendente: a varredura de recuperação a coloca na fila depois
            log.LogWarning(erro, "Foto {FotoId} salva, mas a publicação na fila falhou; a varredura vai recuperá-la.", foto.Id);
        }
    }

    private async Task ExcluirRostosAsync(Foto foto, CancellationToken ct)
    {
        try
        {
            await ia.ExcluirFotoAsync(foto.EventoId, foto.Id, ct);
        }
        catch (Exception erro) when (erro is not OperationCanceledException)
        {
            // segunda passada, contra uma indexação simultânea; a primeira já apagou o que existia
            log.LogWarning(erro, "Não foi possível apagar os rostos da foto {FotoId} no serviço de IA.", foto.Id);
        }
    }

    private async Task EnviarAsync(Repositorio repositorio, string chave, byte[] bytes, string tipo, CancellationToken ct)
    {
        using var conteudo = new MemoryStream(bytes, writable: false);
        await armazenamento.EnviarAsync(repositorio, chave, conteudo, tipo, ct);
    }

    private static async Task<byte[]> LerAsync(ArquivoRecebido arquivo, CancellationToken ct)
    {
        await using var entrada = arquivo.Abrir();
        using var memoria = new MemoryStream((int)arquivo.Tamanho);
        await entrada.CopyToAsync(memoria, ct);
        return memoria.ToArray();
    }

    private async Task<Foto> BuscarAsync(Guid eventoId, Guid fotoId, Solicitante quem, CancellationToken ct)
    {
        await eventos.ObterDoSolicitanteAsync(eventoId, quem, ct);
        return await fotos.ObterAsync(eventoId, fotoId, ct)
            ?? throw new NaoEncontradoException("Foto não encontrada.");
    }

    private FotoResponse Responder(Foto foto) => new(
        foto.Id,
        foto.NomeOriginal,
        foto.Status,
        foto.QuantidadeRostos,
        foto.TamanhoBytes,
        foto.CriadoEm,
        armazenamento.GerarUrlTemporaria(Repositorio.Miniaturas, foto.ChaveMiniatura, ValidadeDasUrls),
        armazenamento.GerarUrlTemporaria(Repositorio.MarcaDagua, foto.ChaveMarcaDagua, ValidadeDasUrls),
        foto.MotivoDaFalha);
}
