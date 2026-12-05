using MoldeMVC_Core.Models;

namespace Pruebas.Unitarias
{
    // PU-01 · Capacidad de aeronave: registrar una ocupación superior a siete se rechaza
    public class PU01_CapacidadAeronaveTests
    {
        private static Vuelo VueloConOcupados(int ocupados)
        {
            var vuelo = Datos.NuevoTramo("UIO", "GYE", new DateTime(2026, 12, 8), "09:00:00", "10:00:00");
            vuelo.AsientosOcupados = ocupados;

            return vuelo;
        }

        [Fact(DisplayName = "PU-01 · La octava ocupación en un vuelo lleno se rechaza")]
        public void OctavaOcupacion_SeRechaza()
        {
            Assert.False(VueloConOcupados(7).PuedeRegistrarOcupacion(1));
        }

        [Fact(DisplayName = "PU-01 · Pedir ocho asientos en un vuelo vacío se rechaza")]
        public void OchoAsientos_SeRechaza()
        {
            Assert.False(VueloConOcupados(0).PuedeRegistrarOcupacion(8));
        }

        [Fact(DisplayName = "PU-01 · Un vuelo sin aeronave no registra ocupación")]
        public void VueloSinAeronave_SeRechaza()
        {
            var vuelo = VueloConOcupados(0);
            vuelo.aeronave = null;

            Assert.False(vuelo.PuedeRegistrarOcupacion(1));
        }

        [Fact(DisplayName = "PU-01 · Control: el séptimo asiento sí se registra")]
        public void SeptimoAsiento_SeAcepta()
        {
            Assert.True(VueloConOcupados(6).PuedeRegistrarOcupacion(1));
        }

        [Theory(DisplayName = "PU-01 · La reserva admite de 1 a 7 pasajeros")]
        [InlineData(0, false)]
        [InlineData(1, true)]
        [InlineData(7, true)]
        [InlineData(8, false)]
        public void CantidadDePasajeros(int cantidad, bool esperado)
        {
            Assert.Equal(esperado, Reserva.CantidadPasajerosValida(cantidad));
        }
    }
}
