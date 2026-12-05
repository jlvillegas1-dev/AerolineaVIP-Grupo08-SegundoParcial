using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using MoldeMVC_Core.Controllers;
using MoldeMVC_Core.Models;

namespace Pruebas.Funcionales
{
    // CP-020 y CP-021 · Check-in: ventana de 48 horas, reserva pagada y reserva propia
    [Collection("Base de datos")]
    public class CP_CheckInTests
    {
        // Vuelo del domingo 3 de enero de 2027 a las 09:00
        private static Vuelo VueloDelDomingo()
        {
            return Datos.NuevoTramo("UIO", "GYE", new DateTime(2027, 1, 3), "09:00:00", "10:00:00");
        }

        [Fact(DisplayName = "CP-020 · Check-in válido 24 horas antes de un vuelo pagado")]
        [Trait("Prioridad", "Alta")]
        public void CP020_CheckInValido()
        {
            var vuelo = VueloDelDomingo();
            var asignacion = Datos.NuevaAsignacion("656f0a000000000000000001", vuelo._id, 1, "CONFIRMADA");

            Assert.Equal("elegible", asignacion.Elegibilidad(vuelo, new DateTime(2027, 1, 2, 9, 0, 0)));
        }

        [Theory(DisplayName = "CP-021 · Check-in no autorizado según el estado y el horario")]
        [Trait("Prioridad", "Crítica")]
        [InlineData("PENDIENTE", "PROGRAMADO", 24, "no_valido")]
        [InlineData("CANCELADA", "PROGRAMADO", 24, "no_valido")]
        [InlineData("CONFIRMADA", "CANCELADO", 24, "no_valido")]
        [InlineData("CONFIRMADA", "PROGRAMADO", 72, "no_habilitado")]
        [InlineData("CONFIRMADA", "PROGRAMADO", -1, "cerrado")]
        public void CP021_CheckInNoAutorizado(string estadoAsiento, string estadoVuelo,
            int horasAntes, string esperado)
        {
            var vuelo = VueloDelDomingo();
            vuelo.estado = estadoVuelo;
            var asignacion = Datos.NuevaAsignacion("656f0a000000000000000001", vuelo._id, 1, estadoAsiento);

            Assert.Equal(esperado, asignacion.Elegibilidad(vuelo, vuelo.Salida.AddHours(-horasAntes)));
        }

        [Fact(DisplayName = "CP-021 · Un pasajero con check-in hecho no lo repite")]
        [Trait("Prioridad", "Crítica")]
        public void CP021_CheckInRepetido()
        {
            var vuelo = VueloDelDomingo();
            var asignacion = Datos.NuevaAsignacion("656f0a000000000000000001", vuelo._id, 1, "CONFIRMADA");
            asignacion.checkIn = new CheckInAsignacion
            {
                idSql = 1,
                fechaRegistro = new DateTime(2027, 1, 2, 9, 0, 0),
                estado = "COMPLETADO"
            };

            Assert.Equal("completado", asignacion.Elegibilidad(vuelo, new DateTime(2027, 1, 2, 10, 0, 0)));
        }

        [Fact(DisplayName = "CP-021 · Un cliente no puede hacer check-in con una reserva ajena")]
        [Trait("Prioridad", "Crítica")]
        public async Task CP021_ReservaAjena()
        {
            await using var alcance = Entorno.Identidad.CreateAsyncScope();
            var controlador = new CheckInController(Entorno.ContextoMongo(),
                alcance.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>());
            Entorno.IniciarSesion(controlador, Entorno.IdMariana, "Cliente");

            // RV00000002 pertenece a otro cliente (carlos.andrade)
            var busqueda = new Asignacion { codigoReserva = "RV00000002", numeroDocumento = "0000000000" };
            var resultado = await controlador.Index(busqueda, null);

            Assert.IsType<ViewResult>(resultado);
            Assert.Contains("No se encontró una reserva con esos datos.",
                Entorno.Errores(controlador.ModelState, ""));
            Assert.Empty((List<Asignacion>)controlador.ViewData["Asignaciones"]!);
        }
    }
}
