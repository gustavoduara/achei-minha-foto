using System.Net.Http.Headers;
using AcheiMinhaFoto.Application.Abstracoes;
using Amazon.Runtime;
using Amazon.S3;
using Amazon.S3.Model;
using Microsoft.Extensions.Options;

namespace AcheiMinhaFoto.Infrastructure.Armazenamento;

/// <summary>Implementação pela API S3, usada com o MinIO.</summary>
public sealed class ArmazenamentoS3 : IArmazenamento, IDisposable
{
    private readonly ArmazenamentoOptions _opcoes;
    private readonly TimeProvider _relogio;
    private readonly AmazonS3Client _interno;
    private readonly AmazonS3Client _publico;
    private readonly Protocol _protocoloPublico;

    public ArmazenamentoS3(IOptions<ArmazenamentoOptions> opcoes, TimeProvider relogio)
    {
        _opcoes = opcoes.Value;
        _relogio = relogio;
        var enderecoPublico = string.IsNullOrWhiteSpace(_opcoes.EndpointPublico) ? _opcoes.Endpoint : _opcoes.EndpointPublico;
        _interno = CriarCliente(_opcoes.Endpoint);
        // a assinatura inclui o host, então a url precisa ser assinada com o endereço público
        _publico = CriarCliente(enderecoPublico);
        _protocoloPublico = enderecoPublico.StartsWith("https://", StringComparison.OrdinalIgnoreCase) ? Protocol.HTTPS : Protocol.HTTP;
    }

    public Task EnviarAsync(Repositorio repositorio, string chave, Stream conteudo, string tipoConteudo, CancellationToken ct) =>
        _interno.PutObjectAsync(new PutObjectRequest
        {
            BucketName = _opcoes.NomeDoBucket(repositorio),
            Key = chave,
            InputStream = conteudo,
            ContentType = tipoConteudo,
            AutoCloseStream = false,
        }, ct);

    public async Task<byte[]> BaixarAsync(Repositorio repositorio, string chave, CancellationToken ct)
    {
        try
        {
            using var resposta = await _interno.GetObjectAsync(_opcoes.NomeDoBucket(repositorio), chave, ct);
            using var memoria = new MemoryStream();
            await resposta.ResponseStream.CopyToAsync(memoria, ct);
            return memoria.ToArray();
        }
        catch (AmazonS3Exception erro) when (erro.StatusCode == System.Net.HttpStatusCode.NotFound)
        {
            throw new FileNotFoundException($"Arquivo {chave} não encontrado em {repositorio}.", erro);
        }
    }

    public Task ExcluirAsync(Repositorio repositorio, string chave, CancellationToken ct) =>
        _interno.DeleteObjectAsync(_opcoes.NomeDoBucket(repositorio), chave, ct);

    public string GerarUrlTemporaria(Repositorio repositorio, string chave, TimeSpan validade, string? nomeParaBaixar = null)
    {
        var pedido = new GetPreSignedUrlRequest
        {
            BucketName = _opcoes.NomeDoBucket(repositorio),
            Key = chave,
            Verb = HttpVerb.GET,
            Protocol = _protocoloPublico,
            Expires = _relogio.GetUtcNow().Add(validade).UtcDateTime,
        };
        if (nomeParaBaixar is not null)
            // o nome vem do fotógrafo: a classe cuida de aspas e acentos (RFC 6266)
            pedido.ResponseHeaderOverrides.ContentDisposition =
                new ContentDispositionHeaderValue("attachment")
                {
                    // "filename" para clientes antigos, só com caracteres seguros; "filename*" com o nome real
                    FileName = $"\"{string.Concat(nomeParaBaixar.Select(c => char.IsAsciiLetterOrDigit(c) || c is '.' or '-' or '_' ? c : '_'))}\"",
                    FileNameStar = nomeParaBaixar,
                }.ToString();

        return _publico.GetPreSignedURL(pedido);
    }

    private AmazonS3Client CriarCliente(string endpoint) => new(
        new BasicAWSCredentials(_opcoes.ChaveDeAcesso, _opcoes.ChaveSecreta),
        new AmazonS3Config
        {
            ServiceURL = endpoint,
            ForcePathStyle = true,
            AuthenticationRegion = "us-east-1",
            // os checksums extras da aws não são necessários em servidores compatíveis
            RequestChecksumCalculation = RequestChecksumCalculation.WHEN_REQUIRED,
            ResponseChecksumValidation = ResponseChecksumValidation.WHEN_REQUIRED,
        });

    public void Dispose()
    {
        _interno.Dispose();
        _publico.Dispose();
    }
}
