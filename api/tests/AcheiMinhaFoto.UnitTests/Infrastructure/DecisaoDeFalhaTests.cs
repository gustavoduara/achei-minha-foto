using AcheiMinhaFoto.Application.Indexacao;
using AcheiMinhaFoto.Infrastructure.Mensageria;

namespace AcheiMinhaFoto.UnitTests.Infrastructure;

public class DecisaoDeFalhaTests
{
    private static readonly PoliticaDeTentativas Politica = PoliticaDeTentativas.Padrao;

    [Theory]
    [InlineData(1, 5)]
    [InlineData(2, 30)]
    [InlineData(3, 120)]
    public void Falha_temporaria_espera_cada_vez_mais(int tentativa, int segundos)
    {
        var decisao = DecisaoDeFalha.Decidir(new FalhaTemporariaException("ia fora do ar"), tentativa, Politica);

        Assert.Equal(AcaoAposFalha.Esperar, decisao.Acao);
        Assert.Equal(TimeSpan.FromSeconds(segundos), decisao.Espera);
    }

    [Fact]
    public void Na_ultima_tentativa_desiste_e_conta_as_tentativas()
    {
        var decisao = DecisaoDeFalha.Decidir(new FalhaTemporariaException("ia fora do ar"), 4, Politica);

        Assert.Equal(AcaoAposFalha.Desistir, decisao.Acao);
        Assert.Null(decisao.Espera);
        Assert.Contains("4 tentativas", decisao.Motivo);
        Assert.Contains("ia fora do ar", decisao.Motivo);
    }

    [Fact]
    public void Falha_permanente_desiste_na_primeira_tentativa()
    {
        var decisao = DecisaoDeFalha.Decidir(new FalhaPermanenteException("imagem inválida"), 1, Politica);

        Assert.Equal(AcaoAposFalha.Desistir, decisao.Acao);
        Assert.Equal("imagem inválida", decisao.Motivo);
    }

    [Fact]
    public void Erro_inesperado_e_tratado_como_temporario()
    {
        var decisao = DecisaoDeFalha.Decidir(new InvalidOperationException("banco caiu"), 1, Politica);

        Assert.Equal(AcaoAposFalha.Esperar, decisao.Acao);
    }
}
