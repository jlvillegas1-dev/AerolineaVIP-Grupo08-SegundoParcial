using MoldeMVC_Core.Models;

namespace Pruebas.Unitarias
{
    // PU-03 · Continuidad de tramos: si el destino de un tramo no coincide con el origen
    // del siguiente (o no hay 60 minutos de conexión), el itinerario se rechaza
    public class PU03_ContinuidadTramosTests
    {
        private static readonly DateTime Domingo = new DateTime(2026, 12, 13);

        [Fact(DisplayName = "PU-03 · Destino Guayaquil y siguiente origen Manta: se rechaza")]
        public void DestinoDistintoDelSiguienteOrigen_SeRechaza()
        {
            var primero = Datos.NuevoTramo("UIO", "GYE", Domingo, "09:00:00", "10:00:00");
            var segundo = Datos.NuevoTramo("MEC", "UIO", Domingo, "14:00:00", "15:00:00");

            Assert.False(Itinerario.ConexionValida(primero, segundo));
            Assert.False(Itinerario.TramosContinuos(new List<Vuelo> { primero, segundo }));
        }

        [Fact(DisplayName = "PU-03 · Conexión de solo 30 minutos: se rechaza")]
        public void ConexionCorta_SeRechaza()
        {
            var primero = Datos.NuevoTramo("UIO", "GYE", Domingo, "09:00:00", "10:00:00");
            var segundo = Datos.NuevoTramo("GYE", "GPS", Domingo, "10:30:00", "12:30:00");

            Assert.False(Itinerario.TramosContinuos(new List<Vuelo> { primero, segundo }));
        }

        [Fact(DisplayName = "PU-03 · Tramos de Galápagos desordenados: se rechaza")]
        public void TramosDesordenados_SeRechaza()
        {
            var vuelos = Datos.VuelosGalapagos(Domingo);
            var desordenados = new List<Vuelo> { vuelos[0], vuelos[2], vuelos[1], vuelos[3] };

            Assert.False(Itinerario.TramosContinuos(desordenados));
        }

        [Fact(DisplayName = "PU-03 · Control: los cuatro tramos de Galápagos son continuos")]
        public void Galapagos_EsContinuo()
        {
            Assert.True(Itinerario.TramosContinuos(Datos.VuelosGalapagos(Domingo)));
        }
    }
}
