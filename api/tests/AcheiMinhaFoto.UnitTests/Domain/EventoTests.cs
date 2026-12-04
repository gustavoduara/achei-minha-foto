using AcheiMinhaFoto.Domain.Comum;
using AcheiMinhaFoto.Domain.Eventos;

namespace AcheiMinhaFoto.UnitTests.Domain;

public class EventoTests
{
    private static readonly DateTimeOffset Agora = new(2026, 12, 4, 12, 0, 0, TimeSpan.Zero);
    private static readonly DadosEvento Dados = new("Formatura", new DateOnly(2026, 12, 10), 12.50m);

    private static Evento Novo(DadosEvento? dados = null) => Evento.Criar(Guid.NewGuid(), dados ?? Dados, Agora);

    [Fact]
    public void Nasce_como_rascunho_com_codigo_e_retencao_padrao()
    {
        var evento = Novo();

        Assert.Equal(StatusEvento.Rascunho, evento.Status);
        Assert.Equal(CodigoAcesso.Tamanho, evento.CodigoAcesso.Length);
        Assert.Equal(new DateOnly(2027, 1, 9), evento.ExcluirBiometriaEm);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(10001)]
    [InlineData(1.999)]
    public void Recusa_preco_invalido(double preco)
    {
        Assert.Throws<RegraDeNegocioException>(() => Novo(Dados with { PrecoPorFoto = (decimal)preco }));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(181)]
    public void Recusa_retencao_fora_do_intervalo(int dias)
    {
        Assert.Throws<RegraDeNegocioException>(() => Novo(Dados with { DiasRetencao = dias }));
    }

    [Fact]
    public void Evento_encerrado_nao_pode_ser_alterado_nem_republicado()
    {
        var evento = Novo();
        evento.Encerrar();

        Assert.Throws<RegraDeNegocioException>(() => evento.Atualizar(Dados));
        Assert.Throws<RegraDeNegocioException>(evento.Publicar);
    }

    [Fact]
    public void Evento_encerrado_nao_aceita_fotos()
    {
        var evento = Novo();
        evento.GarantirQueAceitaFotos();

        evento.Encerrar();

        Assert.Throws<RegraDeNegocioException>(evento.GarantirQueAceitaFotos);
    }

    [Fact]
    public void Atualizar_mantem_o_codigo_de_acesso()
    {
        var evento = Novo();
        var codigo = evento.CodigoAcesso;

        evento.Atualizar(Dados with { Nome = "Casamento", Local = "  " });

        Assert.Equal("Casamento", evento.Nome);
        Assert.Null(evento.Local);
        Assert.Equal(codigo, evento.CodigoAcesso);
    }
}
