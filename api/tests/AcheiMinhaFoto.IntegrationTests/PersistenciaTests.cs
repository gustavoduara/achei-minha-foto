using AcheiMinhaFoto.Domain.Consentimentos;
using AcheiMinhaFoto.Domain.Eventos;
using AcheiMinhaFoto.Domain.Fotos;
using AcheiMinhaFoto.Domain.Pedidos;
using AcheiMinhaFoto.Domain.Usuarios;
using AcheiMinhaFoto.Infrastructure.Persistencia;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AcheiMinhaFoto.IntegrationTests;

[Collection(ApiCollection.Nome)]
public class PersistenciaTests(ApiFactory api)
{
    // entidades que ainda não têm endpoint: garante que o mapeamento grava e lê
    [Fact]
    public async Task Grava_e_le_fotos_pedidos_e_consentimentos()
    {
        var agora = new DateTimeOffset(2026, 12, 4, 12, 0, 0, TimeSpan.Zero);
        var usuario = Usuario.Criar("Ana", Cliente.NovoEmail(), "hash", Perfil.Fotografo, agora);
        var evento = Evento.Criar(usuario.Id, new DadosEvento("Show", new DateOnly(2026, 12, 1), 9.90m), agora);
        evento.Publicar();
        var foto = Foto.Criar(evento.Id, "a.jpg", "jpg", "image/jpeg", 10, agora);
        foto.IniciarProcessamento(agora);
        foto.ConcluirIndexacao(1, agora);
        var pedido = Pedido.Criar(evento, [foto], "comprador@exemplo.test", new string('a', 64), TimeSpan.FromMinutes(30), agora);
        var consentimento = ConsentimentoLGPD.Registrar(evento.Id, "1.0", "Encontrar fotos", new string('a', 64), agora);

        await using (var escopo = api.Services.CreateAsyncScope())
        {
            var db = escopo.ServiceProvider.GetRequiredService<AppDbContext>();
            db.AddRange(usuario, evento, foto, pedido, consentimento);
            await db.SaveChangesAsync();
        }

        await using var leitura = api.Services.CreateAsyncScope();
        var banco = leitura.ServiceProvider.GetRequiredService<AppDbContext>();
        var salvo = await banco.Set<Pedido>().Include(p => p.Itens).SingleAsync(p => p.Id == pedido.Id);

        Assert.Equal(9.90m, salvo.Total);
        Assert.Equal(foto.Id, Assert.Single(salvo.Itens).FotoId);
        Assert.Equal(StatusFoto.Pendente, (await banco.Set<Foto>().SingleAsync(f => f.Id == foto.Id)).Status);
        Assert.True((await banco.Set<ConsentimentoLGPD>().SingleAsync(c => c.Id == consentimento.Id)).EstaAtivo);
    }
}
