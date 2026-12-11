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

    private static readonly DateTimeOffset T1 = DateTimeOffset.UnixEpoch.AddMinutes(1);
    private static readonly DateTimeOffset T2 = DateTimeOffset.UnixEpoch.AddMinutes(2);

    [Fact]
    public void Nasce_com_a_data_de_criacao_como_ultima_mudanca() =>
        Assert.Equal(DateTimeOffset.UnixEpoch, Nova().StatusAlteradoEm);

    [Fact]
    public void Falha_permite_nova_tentativa()
    {
        var foto = Nova();

        foto.IniciarProcessamento(T1);
        foto.RegistrarFalha("ia fora do ar", T1);
        foto.IniciarProcessamento(T2);
        foto.ConcluirIndexacao(3, T2);

        Assert.Equal(StatusFoto.Indexada, foto.Status);
        Assert.Equal(3, foto.QuantidadeRostos);
        Assert.Null(foto.MotivoDaFalha);
        Assert.Equal(T2, foto.StatusAlteradoEm);
    }

    [Fact]
    public void Foto_indexada_nao_volta_atras()
    {
        var foto = Nova();
        foto.IniciarProcessamento(T1);
        foto.ConcluirIndexacao(0, T1);

        foto.RegistrarFalha("erro tardio", T2);

        Assert.Equal(StatusFoto.Indexada, foto.Status);
        Assert.Null(foto.MotivoDaFalha);
        Assert.Equal(T1, foto.StatusAlteradoEm);
        Assert.Throws<RegraDeNegocioException>(() => foto.IniciarProcessamento(T2));
    }

    [Fact]
    public void Nao_conclui_sem_estar_processando() =>
        Assert.Throws<RegraDeNegocioException>(() => Nova().ConcluirIndexacao(1, T1));

    [Fact]
    public void Processando_pode_ser_retomado_depois_de_uma_queda()
    {
        var foto = Nova();
        foto.IniciarProcessamento(T1);

        foto.IniciarProcessamento(T2);

        Assert.Equal(StatusFoto.Processando, foto.Status);
        Assert.Equal(T2, foto.StatusAlteradoEm);
    }

    [Fact]
    public void Falha_guarda_o_motivo_limitado()
    {
        var foto = Nova();

        foto.RegistrarFalha(new string('x', 900), T1);

        Assert.Equal(StatusFoto.Falhou, foto.Status);
        Assert.Equal(Foto.TamanhoMaximoMotivoDaFalha, foto.MotivoDaFalha!.Length);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Falha_sem_motivo_recebe_um_texto_padrao(string motivo)
    {
        var foto = Nova();

        foto.RegistrarFalha(motivo, T1);

        Assert.False(string.IsNullOrWhiteSpace(foto.MotivoDaFalha));
    }

    [Fact]
    public void Reenfileirar_volta_para_pendente_e_limpa_o_motivo()
    {
        var foto = Nova();
        foto.RegistrarFalha("falhou", T1);

        foto.Reenfileirar(T2);

        Assert.Equal(StatusFoto.Pendente, foto.Status);
        Assert.Null(foto.MotivoDaFalha);
        Assert.Equal(T2, foto.StatusAlteradoEm);
    }

    [Theory]
    [InlineData(StatusFoto.Pendente)]
    [InlineData(StatusFoto.Processando)]
    [InlineData(StatusFoto.Indexada)]
    public void So_reenfileira_foto_que_falhou(StatusFoto estado)
    {
        var foto = Nova();
        if (estado >= StatusFoto.Processando) foto.IniciarProcessamento(T1);
        if (estado == StatusFoto.Indexada) foto.ConcluirIndexacao(1, T1);

        Assert.Throws<RegraDeNegocioException>(() => foto.Reenfileirar(T2));
    }

    [Fact]
    public void Renovar_espera_so_muda_a_data()
    {
        var foto = Nova();

        foto.RenovarEspera(T2);

        Assert.Equal(StatusFoto.Pendente, foto.Status);
        Assert.Equal(T2, foto.StatusAlteradoEm);
    }

    [Fact]
    public void Nao_renova_espera_de_foto_que_falhou()
    {
        var foto = Nova();
        foto.RegistrarFalha("erro", T1);

        Assert.Throws<RegraDeNegocioException>(() => foto.RenovarEspera(T2));
    }
}
