using AcheiMinhaFoto.Domain.Comum;
using AcheiMinhaFoto.Domain.Fotos;

namespace AcheiMinhaFoto.UnitTests.Domain;

public class FotoTests
{
    private static Foto Nova(long tamanho = 100) =>
        Foto.Criar(Guid.NewGuid(), "a.jpg", "jpg", "image/jpeg", tamanho, DateTimeOffset.UnixEpoch);

    [Fact]
    public void Nasce_pendente() => Assert.Equal(StatusFoto.Pendente, Nova().Status);

    [Fact]
    public void As_chaves_nao_usam_o_nome_do_arquivo()
    {
        var foto = Foto.Criar(Guid.NewGuid(), "../../segredo.png", "png", "image/png", 1, DateTimeOffset.UnixEpoch);

        Assert.Equal($"eventos/{foto.EventoId:N}/{foto.Id:N}.png", foto.ChaveOriginal);
        Assert.EndsWith($"{foto.Id:N}.jpg", foto.ChaveMiniatura);
    }

    [Fact]
    public void Recusa_arquivo_vazio() => Assert.Throws<RegraDeNegocioException>(() => Nova(0));

    [Fact]
    public void Falha_permite_nova_tentativa()
    {
        var foto = Nova();

        foto.IniciarProcessamento();
        foto.RegistrarFalha();
        foto.IniciarProcessamento();
        foto.ConcluirIndexacao(3);

        Assert.Equal(StatusFoto.Indexada, foto.Status);
        Assert.Equal(3, foto.QuantidadeRostos);
    }

    [Fact]
    public void Foto_indexada_nao_volta_atras()
    {
        var foto = Nova();
        foto.IniciarProcessamento();
        foto.ConcluirIndexacao(0);

        foto.RegistrarFalha();

        Assert.Equal(StatusFoto.Indexada, foto.Status);
        Assert.Throws<RegraDeNegocioException>(foto.IniciarProcessamento);
    }

    [Fact]
    public void Nao_conclui_sem_estar_processando() =>
        Assert.Throws<RegraDeNegocioException>(() => Nova().ConcluirIndexacao(1));
}
