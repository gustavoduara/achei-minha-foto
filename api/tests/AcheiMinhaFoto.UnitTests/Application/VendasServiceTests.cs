using AcheiMinhaFoto.Application.Pedidos;

namespace AcheiMinhaFoto.UnitTests.Application;

public class VendasServiceTests
{
    [Theory]
    [InlineData("ana@exemplo.com", "a***@exemplo.com")]
    [InlineData("b@x.io", "b***@x.io")]
    [InlineData("sem-arroba", "***")]
    [InlineData("@x.io", "***")]
    [InlineData("", "***")]
    public void Mascara_o_email_do_comprador(string email, string esperado) =>
        Assert.Equal(esperado, VendasService.MascararEmail(email));
}
