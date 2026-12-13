namespace AcheiMinhaFoto.Api.Seguranca;

/// <summary>
/// O .env.example traz valores "troque-...", suficientes para passar na validação de tamanho. Fora do
/// desenvolvimento, subir com eles seria usar um segredo público: a API se recusa.
/// </summary>
public static class ConferenciaDeSegredos
{
    private static readonly string[] Segredos =
    [
        "Jwt:Chave",
        "Ia:ChaveApi",
        "RabbitMq:Senha",
        "Armazenamento:ChaveSecreta",
        "ConnectionStrings:Postgres",
        "AdminInicial:Senha",
    ];

    public static void Exigir(IConfiguration configuracao, IHostEnvironment ambiente)
    {
        if (ambiente.IsDevelopment() || ambiente.IsEnvironment("Testing"))
            return;

        var fracos = Segredos.Where(c => configuracao[c] is { } valor && valor.Contains("troque-", StringComparison.OrdinalIgnoreCase)).ToArray();
        if (fracos.Length > 0)
            throw new InvalidOperationException(
                $"Estes valores ainda são os de exemplo do .env.example e precisam ser trocados antes de rodar fora do desenvolvimento: {string.Join(", ", fracos)}.");
    }
}
