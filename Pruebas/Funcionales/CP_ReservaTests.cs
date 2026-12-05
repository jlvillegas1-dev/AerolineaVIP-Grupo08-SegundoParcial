using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using MongoDB.Bson;
using MongoDB.Driver;
using MoldeMVC_Core.Controllers;
using MoldeMVC_Core.Models;

namespace Pruebas.Funcionales
{
    // CP-014, CP-015, CP-016, CP-019 y CP-026 · Pasajeros, reservas y cancelación
    [Collection("Base de datos")]
    public class CP_ReservaTests
    {
        private static readonly DateTime Martes = new DateTime(2027, 1, 5);

        [Fact(DisplayName = "CP-014 · Pasajero sin apellidos y con correo inválido: se informan errores")]
        [Trait("Prioridad", "Alta")]
        public void CP014_DatosObligatorios()
        {
            var pasajero = Datos.NuevoPasajero("Ana", "", "1710034065");
            pasajero.correo = "correo-invalido";

            var estado = Entorno.Validar(pasajero);

            Assert.False(estado.IsValid);
            Assert.Contains("Ingrese los apellidos.", Entorno.Errores(estado, "apellidos"));
            Assert.Contains("Ingrese un correo válido.", Entorno.Errores(estado, "correo"));
        }

        [Fact(DisplayName = "CP-014 · Cédula con dígito verificador incorrecto: se rechaza")]
        [Trait("Prioridad", "Alta")]
        public void CP014_CedulaInvalida()
        {
            var pasajero = Datos.NuevoPasajero("Ana", "Pérez", "1710034066");

            Assert.False(pasajero.CedulaValida(pasajero.numeroDocumento));
            Assert.True(pasajero.CedulaValida("1710034065"));
        }

        [Fact(DisplayName = "CP-015 · Reserva nueva: asientos válidos, total y código identificable")]
        [Trait("Prioridad", "Crítica")]
        public void CP015_CreacionDeReserva()
        {
            var vuelo = Datos.NuevoTramo("UIO", "GYE", Martes, "09:00:00", "10:00:00");
            var reserva = new Reserva
            {
                codigoReserva = "RV00000123",
                estado = "PENDIENTE",
                fechaCreacion = new DateTime(2027, 1, 1, 10, 0, 0),
                fechaExpiracion = new DateTime(2027, 1, 1, 11, 0, 0),
                cantidadPasajeros = 2,
                asientosElegidos = new List<int> { 1, 2 }
            };

            var errores = reserva.ErroresAsientos(
                new List<Vuelo> { vuelo },
                new List<Aeronave> { Datos.NuevaAeronave("aeronave-1") },
                new List<Asignacion>());

            Assert.Empty(errores);
            Assert.True(vuelo.PuedeRegistrarOcupacion(reserva.Cantidad));
            Assert.Equal(900m, Reserva.Total(new List<Vuelo> { vuelo }, reserva.Cantidad));
            Assert.Equal("RV00000123", reserva.CodigoTexto);
            Assert.Equal("01/01/2027 11:00", reserva.ExpiraTexto);
        }

        [Fact(DisplayName = "CP-015 · Al pagar, la reserva queda confirmada y sin expiración")]
        [Trait("Prioridad", "Crítica")]
        public void CP015_ReservaConfirmada()
        {
            var reserva = new Reserva
            {
                codigoReserva = "RV00000123",
                estado = "PENDIENTE",
                fechaExpiracion = new DateTime(2027, 1, 1, 11, 0, 0)
            };

            Assert.True(reserva.CambiarEstado("CONFIRMADA"));
            Assert.Equal("CONFIRMADA", reserva.estado);
            Assert.Equal("No expira", reserva.ExpiraTexto);
        }

        [Fact(DisplayName = "CP-016 · Mis reservas muestra solo las reservas del cliente")]
        [Trait("Prioridad", "Alta")]
        public async Task CP016_SoloReservasPropias()
        {
            await using var alcance = Entorno.Identidad.CreateAsyncScope();
            var controlador = new ReservacionController(Entorno.ContextoMongo(),
                alcance.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>(),
                NullLogger<ReservacionController>.Instance);
            Entorno.IniciarSesion(controlador, Entorno.IdMariana, "Cliente");

            var resultado = await controlador.MisReservas();

            var reservas = Assert.IsType<List<Reserva>>(Assert.IsType<ViewResult>(resultado).Model);
            Assert.NotEmpty(reservas);
            Assert.All(reservas, r => Assert.Equal(Entorno.IdMariana, r.usuarioId));
            Assert.Contains(reservas, r => r.codigoReserva == "RV00000001");
            Assert.DoesNotContain(reservas, r => r.codigoReserva == "RV00000002");
        }

        [Fact(DisplayName = "CP-019 · Cancelar una reserva confirmada de un vuelo futuro")]
        [Trait("Prioridad", "Alta")]
        public void CP019_CancelacionPermitida()
        {
            var vuelo = Datos.NuevoTramo("UIO", "GYE", Martes, "09:00:00", "10:00:00");
            var asignacion = Datos.NuevaAsignacion("656f0a000000000000000001", vuelo._id, 1, "CONFIRMADA");
            var reserva = new Reserva
            {
                codigoReserva = "RV00000123",
                estado = "CONFIRMADA",
                motivoCancelacion = "Cambio de planes del viaje"
            };
            var vuelos = new Dictionary<string, Vuelo> { [vuelo._id] = vuelo };

            var errores = reserva.ErroresCancelacion(new List<Asignacion> { asignacion }, vuelos,
                new DateTime(2027, 1, 1, 8, 0, 0));

            Assert.Empty(errores);
            Assert.True(reserva.MotivoCancelacionValido());
            Assert.True(reserva.CambiarEstado("CANCELADA"));
            Assert.Equal("CANCELADA", reserva.estado);
        }

        [Fact(DisplayName = "CP-019 · No se cancela si el vuelo ya salió y hay check-in")]
        [Trait("Prioridad", "Alta")]
        public void CP019_CancelacionNoPermitida()
        {
            var vuelo = Datos.NuevoTramo("UIO", "GYE", Martes, "09:00:00", "10:00:00");
            var asignacion = Datos.NuevaAsignacion("656f0a000000000000000001", vuelo._id, 1, "CONFIRMADA");
            asignacion.checkIn = new CheckInAsignacion
            {
                idSql = 1,
                fechaRegistro = new DateTime(2027, 1, 4, 9, 0, 0),
                estado = "COMPLETADO"
            };
            var reserva = new Reserva { codigoReserva = "RV00000123", estado = "CONFIRMADA" };
            var vuelos = new Dictionary<string, Vuelo> { [vuelo._id] = vuelo };

            var errores = reserva.ErroresCancelacion(new List<Asignacion> { asignacion }, vuelos,
                new DateTime(2027, 1, 5, 9, 30, 0));

            Assert.Equal(2, errores.Count);
        }

        [Fact(DisplayName = "CP-019 · Un asiento cancelado deja de ocupar inventario (catálogo)")]
        [Trait("Prioridad", "Alta")]
        public async Task CP019_InventarioLiberado()
        {
            var contexto = Entorno.ContextoMongo();
            var estados = await contexto.Catalogos.Find(c => c.tipo == "EstadoAsignacion").ToListAsync();

            Assert.False(estados.First(c => c.codigo == "CANCELADA").ocupaInventario);
            Assert.True(estados.First(c => c.codigo == "CONFIRMADA").ocupaInventario);
        }

        [Fact(DisplayName = "CP-026 · Reservar un vuelo inexistente se rechaza y no se guarda nada")]
        [Trait("Prioridad", "Crítica")]
        public async Task CP026_VueloInexistente()
        {
            var contexto = Entorno.ContextoMongo();
            await using var alcance = Entorno.Identidad.CreateAsyncScope();
            var controlador = new ReservacionController(contexto,
                alcance.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>(),
                NullLogger<ReservacionController>.Instance);
            Entorno.IniciarSesion(controlador, Entorno.IdMariana, "Cliente");
            var antes = await contexto.Reservas.CountDocumentsAsync(Builders<Reserva>.Filter.Empty);

            var reserva = new Reserva
            {
                opcionId = ObjectId.GenerateNewId().ToString(),
                cantidadPasajeros = 1,
                asientosElegidos = new List<int> { 1 },
                aceptaCondiciones = true
            };
            var resultado = await controlador.Confirmar(reserva, null);

            var redireccion = Assert.IsType<RedirectToActionResult>(resultado);
            Assert.Equal("Buscar", redireccion.ActionName);
            var despues = await contexto.Reservas.CountDocumentsAsync(Builders<Reserva>.Filter.Empty);
            Assert.Equal(antes, despues);
        }

        [Fact(DisplayName = "CP-026 · Consultar disponibilidad de un vuelo inexistente responde 404")]
        [Trait("Prioridad", "Crítica")]
        public async Task CP026_DisponibilidadInexistente()
        {
            var controlador = new BusquedaController(Entorno.ContextoMongo());

            var resultado = await controlador.Disponibilidad(ObjectId.GenerateNewId().ToString(), 1);

            Assert.IsType<NotFoundResult>(resultado);
        }
    }
}
