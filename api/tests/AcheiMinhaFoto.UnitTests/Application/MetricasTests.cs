using System.Diagnostics.Metrics;
using AcheiMinhaFoto.Application.Comum;

namespace AcheiMinhaFoto.UnitTests.Application;

public class MetricasTests
{
    [Fact]
    public void Publica_os_contadores_do_negocio_com_seus_rotulos()
    {
        // o medidor é do processo inteiro: outros testes também podem contar enquanto este escuta
        var vistas = new List<(string Nome, string Rotulos)>();
        using var ouvinte = new MeterListener();
        ouvinte.InstrumentPublished = (instrumento, o) =>
        {
            if (instrumento.Meter.Name == Metricas.Nome)
                o.EnableMeasurementEvents(instrumento);
        };
        ouvinte.SetMeasurementEventCallback<long>((instrumento, _, rotulos, _) =>
        {
            var texto = string.Join(",", rotulos.ToArray().Select(r => $"{r.Key}={r.Value}"));
            lock (vistas)
                vistas.Add((instrumento.Name, texto));
        });
        ouvinte.Start();

        Metricas.FotoIndexada();
        Metricas.FotoComFalha();
        Metricas.BuscaAtendida(true);
        Metricas.PedidoPago();

        lock (vistas)
        {
            Assert.Contains(("acheiminhafoto.fotos.processadas", "resultado=indexada"), vistas);
            Assert.Contains(("acheiminhafoto.fotos.processadas", "resultado=falha"), vistas);
            Assert.Contains(("acheiminhafoto.buscas", "achou=True"), vistas);
            Assert.Contains(("acheiminhafoto.pedidos.pagos", ""), vistas);
        }
    }
}
