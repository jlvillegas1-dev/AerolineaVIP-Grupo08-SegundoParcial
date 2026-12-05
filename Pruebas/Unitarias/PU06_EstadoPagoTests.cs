using MoldeMVC_Core.Models;

namespace Pruebas.Unitarias
{
    // PU-06 · Estado de pago: un pago rechazado no se presenta como pagado
    public class PU06_EstadoPagoTests
    {
        [Fact(DisplayName = "PU-06 · Un pago rechazado no deja la compra pagada")]
        public void PagoRechazado_NoEsPagado()
        {
            var compra = new Compra { estado = "PENDIENTE" };

            compra.RegistrarPago(new PagoCompra { estado = "RECHAZADO", importe = 450m });

            Assert.Equal("PENDIENTE", compra.estado);
            Assert.False(compra.EstaPagada);
        }

        [Fact(DisplayName = "PU-06 · Compra marcada PAGADA solo con pagos rechazados: no está pagada")]
        public void PagadaSinPagoAprobado_NoEsPagado()
        {
            var compra = new Compra { estado = "PAGADA" };
            compra.pagos.Add(new PagoCompra { estado = "RECHAZADO", importe = 450m });

            Assert.False(compra.EstaPagada);
        }

        [Fact(DisplayName = "PU-06 · Una tarjeta terminada en 0000 se simula como rechazada")]
        public void TarjetaTerminadaEnCeros_EsRechazada()
        {
            var compra = new Compra { numeroTarjeta = "4111 1111 1111 0000" };

            Assert.False(compra.PagoAprobado());
        }

        [Fact(DisplayName = "PU-06 · Control: un pago aprobado sí deja la compra pagada")]
        public void PagoAprobado_EsPagado()
        {
            var compra = new Compra { estado = "PENDIENTE" };

            compra.RegistrarPago(new PagoCompra { estado = "APROBADO", importe = 450m });

            Assert.Equal("PAGADA", compra.estado);
            Assert.True(compra.EstaPagada);
        }
    }
}
