using AcheiMinhaFoto.Domain.Eventos;

namespace AcheiMinhaFoto.UnitTests.Domain;

public class CodigoAcessoTests
{
    [Fact]
    public void Gerar_usa_apenas_o_alfabeto_permitido()
    {
        var codigo = CodigoAcesso.Gerar();

        Assert.Equal(CodigoAcesso.Tamanho, codigo.Length);
        Assert.All(codigo, letra => Assert.Contains(letra, CodigoAcesso.Alfabeto));
    }

    [Fact]
    public void Gerar_nao_repete_em_uma_amostra()
    {
        var codigos = Enumerable.Range(0, 1000).Select(_ => CodigoAcesso.Gerar()).ToHashSet();

        Assert.Equal(1000, codigos.Count);
    }

    [Fact]
    public void Normalizar_aceita_minusculas_e_espacos()
    {
        Assert.Equal("ABC234", CodigoAcesso.Normalizar(" abc234 "));
    }
}
