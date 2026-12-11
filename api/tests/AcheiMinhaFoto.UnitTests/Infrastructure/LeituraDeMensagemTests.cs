using System.Text;
using AcheiMinhaFoto.Application.Indexacao;
using AcheiMinhaFoto.Infrastructure.Mensageria;

namespace AcheiMinhaFoto.UnitTests.Infrastructure;

public class LeituraDeMensagemTests
{
    private static readonly Guid Foto = Guid.NewGuid();
    private static readonly Guid Evento = Guid.NewGuid();

    private static ReadOnlyMemory<byte> Corpo(string json) => Encoding.UTF8.GetBytes(json);

    private static string Valido => $$"""{"fotoId":"{{Foto}}","eventoId":"{{Evento}}"}""";

    [Fact]
    public void Le_os_ids_e_a_tentativa_do_cabecalho()
    {
        var cabecalhos = new Dictionary<string, object?> { [PublicadorDeIndexacao.CabecalhoDeTentativa] = 3 };

        var mensagem = PublicadorDeIndexacao.Ler(Corpo(Valido), cabecalhos);

        Assert.Equal(new MensagemDeIndexacao(Foto, Evento, 3), mensagem);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(0)]
    [InlineData(-2)]
    [InlineData("três")]
    public void Sem_cabecalho_valido_a_tentativa_e_a_primeira(object? valor)
    {
        var cabecalhos = new Dictionary<string, object?> { [PublicadorDeIndexacao.CabecalhoDeTentativa] = valor };

        Assert.Equal(1, PublicadorDeIndexacao.Ler(Corpo(Valido), cabecalhos)!.Tentativa);
        Assert.Equal(1, PublicadorDeIndexacao.Ler(Corpo(Valido), null)!.Tentativa);
    }

    [Theory]
    [InlineData("")]
    [InlineData("não é json")]
    [InlineData("{}")]
    [InlineData("null")]
    [InlineData("""{"fotoId":"00000000-0000-0000-0000-000000000000","eventoId":"00000000-0000-0000-0000-000000000000"}""")]
    [InlineData("""{"fotoId":"abc","eventoId":"def"}""")]
    public void Mensagem_ilegivel_ou_sem_ids_vira_nulo(string json) =>
        Assert.Null(PublicadorDeIndexacao.Ler(Corpo(json), null));
}
