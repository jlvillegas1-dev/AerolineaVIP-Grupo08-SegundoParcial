using MoldeMVC_Core.Models;

namespace Pruebas.Unitarias
{
    // PU-02 · Validación de itinerario: una fecha que no coincide con el día de operación
    // no se considera un vuelo programado válido
    public class PU02_ValidacionItinerarioTests
    {
        private static readonly DateTime Martes = new DateTime(2026, 12, 8);
        private static readonly DateTime Miercoles = new DateTime(2026, 12, 9);

        [Fact(DisplayName = "PU-02 · La frecuencia de los martes no opera un miércoles")]
        public void FrecuenciaDeMartes_NoOperaMiercoles()
        {
            var frecuencia = new FrecuenciaRuta
            {
                idSql = 1,
                diaSemana = 2,
                horaSalida = "09:00:00",
                horaLlegada = "10:00:00",
                activa = true
            };

            Assert.False(frecuencia.OperaEnFecha(Miercoles));
            Assert.True(frecuencia.OperaEnFecha(Martes));
        }

        [Fact(DisplayName = "PU-02 · Un vuelo con fecha distinta al día de su frecuencia no es válido")]
        public void VueloEnOtroDia_NoEsValido()
        {
            var vuelo = Datos.NuevoTramo("UIO", "GYE", Martes, "09:00:00", "10:00:00");
            vuelo.fechaOperacion = Miercoles;

            Assert.False(vuelo.FechaCoincideConFrecuencia());
        }

        [Fact(DisplayName = "PU-02 · Control: el vuelo en su día de operación sí es válido")]
        public void VueloEnSuDia_EsValido()
        {
            var vuelo = Datos.NuevoTramo("UIO", "GYE", Martes, "09:00:00", "10:00:00");

            Assert.True(vuelo.FechaCoincideConFrecuencia());
        }

        [Theory(DisplayName = "PU-02 · Número del día: lunes = 1 y domingo = 7")]
        [InlineData(2026, 12, 7, 1)]
        [InlineData(2026, 12, 8, 2)]
        [InlineData(2026, 12, 13, 7)]
        public void NumeroDelDia(int anio, int mes, int dia, int esperado)
        {
            Assert.Equal(esperado, Vuelo.DiaSemana(new DateTime(anio, mes, dia)));
        }
    }
}
