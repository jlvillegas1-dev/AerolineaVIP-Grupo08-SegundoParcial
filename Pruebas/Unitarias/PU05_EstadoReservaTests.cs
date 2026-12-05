using MoldeMVC_Core.Models;

namespace Pruebas.Unitarias
{
    // PU-05 · Estado de reserva: una transición no permitida no cambia el estado
    public class PU05_EstadoReservaTests
    {
        [Theory(DisplayName = "PU-05 · Transición no permitida: el estado queda igual")]
        [InlineData("CANCELADA", "CONFIRMADA")]
        [InlineData("CANCELADA", "PENDIENTE")]
        [InlineData("EXPIRADA", "CONFIRMADA")]
        [InlineData("CONFIRMADA", "PENDIENTE")]
        [InlineData("CONFIRMADA", "EXPIRADA")]
        public void TransicionNoPermitida_NoCambiaElEstado(string actual, string nuevo)
        {
            var reserva = new Reserva { codigoReserva = "RV00000123", estado = actual };

            Assert.False(reserva.CambiarEstado(nuevo));
            Assert.Equal(actual, reserva.estado);
        }

        [Theory(DisplayName = "PU-05 · Control: transiciones permitidas")]
        [InlineData("PENDIENTE", "CONFIRMADA")]
        [InlineData("PENDIENTE", "CANCELADA")]
        [InlineData("PENDIENTE", "EXPIRADA")]
        [InlineData("CONFIRMADA", "CANCELADA")]
        public void TransicionPermitida(string actual, string nuevo)
        {
            Assert.True(Reserva.TransicionPermitida(actual, nuevo));
        }

        [Fact(DisplayName = "PU-05 · Al confirmar, la reserva ya no expira")]
        public void Confirmar_QuitaLaExpiracion()
        {
            var reserva = new Reserva
            {
                codigoReserva = "RV00000123",
                estado = "PENDIENTE",
                fechaExpiracion = new DateTime(2026, 12, 8, 11, 0, 0)
            };

            Assert.True(reserva.CambiarEstado("CONFIRMADA"));
            Assert.Equal("CONFIRMADA", reserva.estado);
            Assert.Null(reserva.fechaExpiracion);
        }
    }
}
