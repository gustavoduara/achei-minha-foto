using Microsoft.Extensions.Options;
using RabbitMQ.Client;

namespace AcheiMinhaFoto.Infrastructure.Mensageria;

/// <summary>Uma conexão compartilhada, aberta sob demanda e recriada se cair de vez.</summary>
public sealed class ConexaoRabbitMq(IOptions<RabbitMqOptions> opcoes) : IAsyncDisposable
{
    private readonly SemaphoreSlim _trava = new(1, 1);
    private IConnection? _conexao;

    public async Task<IConnection> ObterAsync(CancellationToken ct)
    {
        if (_conexao is { IsOpen: true })
            return _conexao;

        await _trava.WaitAsync(ct);
        try
        {
            if (_conexao is { IsOpen: true })
                return _conexao;

            if (_conexao is not null)
                await _conexao.DisposeAsync();

            var o = opcoes.Value;
            var fabrica = new ConnectionFactory
            {
                HostName = o.Host,
                Port = o.Porta,
                UserName = o.Usuario,
                Password = o.Senha,
                VirtualHost = o.VirtualHost,
                ClientProvidedName = "achei-minha-foto-api",
                // sem recuperação automática do cliente: ela não refez o consumidor depois de o broker reiniciar
                // (fila com 0 consumidores). Quem recomeça do zero é o consumidor, e esta classe recria a conexão.
                AutomaticRecoveryEnabled = false,
                TopologyRecoveryEnabled = false,
            };
            _conexao = await fabrica.CreateConnectionAsync(ct);
            return _conexao;
        }
        finally
        {
            _trava.Release();
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_conexao is not null)
            await _conexao.DisposeAsync();
        _trava.Dispose();
    }
}
