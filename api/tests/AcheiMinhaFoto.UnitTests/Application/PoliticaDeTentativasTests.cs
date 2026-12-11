using AcheiMinhaFoto.Application.Indexacao;

namespace AcheiMinhaFoto.UnitTests.Application;

public class PoliticaDeTentativasTests
{
    [Fact]
    public void Padrao_tem_quatro_tentativas_com_espera_crescente()
    {
        var politica = PoliticaDeTentativas.Padrao;

        Assert.Equal(4, politica.MaximoDeTentativas);
        Assert.Equal(TimeSpan.FromSeconds(5), politica.EsperaApos(1));
        Assert.Equal(TimeSpan.FromSeconds(30), politica.EsperaApos(2));
        Assert.Equal(TimeSpan.FromMinutes(2), politica.EsperaApos(3));
    }

    [Theory]
    [InlineData(4)]
    [InlineData(10)]
    public void Depois_da_ultima_tentativa_nao_ha_espera(int tentativa) =>
        Assert.Null(PoliticaDeTentativas.Padrao.EsperaApos(tentativa));

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Tentativa_invalida_nao_tem_espera(int tentativa) =>
        Assert.Null(PoliticaDeTentativas.Padrao.EsperaApos(tentativa));

    [Fact]
    public void Recusa_espera_zero_ou_decrescente()
    {
        Assert.Throws<ArgumentException>(() => new PoliticaDeTentativas([TimeSpan.Zero]));
        Assert.Throws<ArgumentException>(() => new PoliticaDeTentativas([TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(5)]));
    }

    [Fact]
    public void Sem_esperas_so_ha_uma_tentativa()
    {
        var politica = new PoliticaDeTentativas([]);

        Assert.Equal(1, politica.MaximoDeTentativas);
        Assert.Null(politica.EsperaApos(1));
    }
}
