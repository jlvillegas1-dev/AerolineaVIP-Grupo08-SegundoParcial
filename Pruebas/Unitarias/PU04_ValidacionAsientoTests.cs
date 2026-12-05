using MoldeMVC_Core.Models;

namespace Pruebas.Unitarias
{
    // PU-04 · Validación de asiento: la asignación a un asiento que no existe no se acepta
    public class PU04_ValidacionAsientoTests
    {
        private static List<string> ErroresAlElegir(int asiento)
        {
            var vuelo = Datos.NuevoTramo("UIO", "GYE", new DateTime(2026, 12, 8), "09:00:00", "10:00:00");
            var reserva = new Reserva
            {
                cantidadPasajeros = 1,
                asientosElegidos = new List<int> { asiento }
            };

            return reserva.ErroresAsientos(
                new List<Vuelo> { vuelo },
                new List<Aeronave> { Datos.NuevaAeronave("aeronave-1") },
                new List<Asignacion>());
        }

        [Theory(DisplayName = "PU-04 · Un número de asiento fuera del Phenom 300E no es válido")]
        [InlineData(0)]
        [InlineData(8)]
        [InlineData(-3)]
        public void AsientoInexistente_NoEsValido(int asiento)
        {
            Assert.False(Datos.NuevaAeronave("aeronave-1").AsientoValido(asiento));
        }

        [Fact(DisplayName = "PU-04 · Reservar el asiento 9 no se acepta")]
        public void ReservarAsientoInexistente_NoSeAcepta()
        {
            var errores = ErroresAlElegir(9);

            Assert.Single(errores);
            Assert.Contains("no existe", errores[0]);
        }

        [Fact(DisplayName = "PU-04 · Control: el asiento 3 (2I) libre sí se acepta")]
        public void AsientoValido_SeAcepta()
        {
            Assert.Empty(ErroresAlElegir(3));
        }
    }
}
