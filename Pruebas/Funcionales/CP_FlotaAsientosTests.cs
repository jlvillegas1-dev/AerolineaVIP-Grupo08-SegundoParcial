using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using MongoDB.Bson;
using MongoDB.Driver;
using MoldeMVC_Core.Controllers;
using MoldeMVC_Core.Models;

namespace Pruebas.Funcionales
{
    // CP-009 a CP-013 · Capacidad, disponibilidad de aeronaves, asientos y concurrencia
    [Collection("Base de datos")]
    public class CP_FlotaAsientosTests
    {
        private static readonly DateTime Martes = new DateTime(2026, 12, 8);

        private static List<string> ErroresAlElegir(Reserva reserva, Vuelo vuelo, List<Asignacion> ocupadas)
        {
            return reserva.ErroresAsientos(
                new List<Vuelo> { vuelo },
                new List<Aeronave> { Datos.NuevaAeronave("aeronave-1") },
                ocupadas);
        }

        [Fact(DisplayName = "CP-009 · Una octava ocupación en el Phenom 300E se rechaza")]
        [Trait("Prioridad", "Crítica")]
        public void CP009_LimiteDeSieteAsientos()
        {
            var vuelo = Datos.NuevoTramo("UIO", "MEC", new DateTime(2026, 12, 7), "09:00:00", "10:00:00");
            vuelo.AsientosOcupados = 7;

            Assert.Equal<int?>(0, vuelo.AsientosDisponibles);
            Assert.False(vuelo.PuedeRegistrarOcupacion(1));
        }

        [Fact(DisplayName = "CP-010 · Aeronave con horario cruzado (menos de 60 min): se rechaza")]
        [Trait("Prioridad", "Crítica")]
        public void CP010_ConflictoDeHorario()
        {
            // La aeronave ya vuela 09:00-10:00 ese día
            Assert.True(Vuelo.HorariosEnConflicto("10:30:00", "11:30:00", "09:00:00", "10:00:00"));
            Assert.True(Vuelo.HorariosEnConflicto("09:30:00", "10:30:00", "09:00:00", "10:00:00"));
        }

        [Fact(DisplayName = "CP-010 · Control: con 60 minutos de margen la asignación se acepta")]
        [Trait("Prioridad", "Crítica")]
        public void CP010_SinConflicto()
        {
            Assert.False(Vuelo.HorariosEnConflicto("11:00:00", "12:00:00", "09:00:00", "10:00:00"));
        }

        [Fact(DisplayName = "CP-011 · Una aeronave en mantenimiento no se asigna a un vuelo nuevo")]
        [Trait("Prioridad", "Crítica")]
        public async Task CP011_AeronaveNoDisponible()
        {
            var contexto = Entorno.ContextoMongo();
            var numero = Random.Shared.Next(1000, 9999);

            // Aeronave temporal en MANTENIMIENTO: se borra al terminar la prueba
            var aeronave = Datos.NuevaAeronave(ObjectId.GenerateNewId().ToString());
            aeronave.idSql = 900000 + numero;
            aeronave.matricula = "XUNIT-" + numero;
            aeronave.estado = "MANTENIMIENTO";

            var ruta = await contexto.Rutas.Find(r => r.activa).FirstAsync();
            var frecuencia = ruta.frecuencias.First(f => f.activa);
            var fecha = new DateTime(2027, 3, 1);
            fecha = fecha.AddDays((frecuencia.diaSemana - Vuelo.DiaSemana(fecha) + 7) % 7);

            await contexto.Aeronaves.InsertOneAsync(aeronave);

            try
            {
                var controlador = new VueloController(contexto, NullLogger<VueloController>.Instance);
                var formulario = new Vuelo
                {
                    frecuenciaIdSql = frecuencia.idSql,
                    fechaOperacion = fecha,
                    aeronaveId = aeronave._id,
                    estado = "PROGRAMADO"
                };

                var resultado = await controlador.Create(formulario);

                Assert.IsType<ViewResult>(resultado);
                Assert.Contains("La aeronave seleccionada no está disponible.",
                    Entorno.Errores(controlador.ModelState, "aeronaveId"));
                Assert.Equal(0L, await contexto.Vuelos.CountDocumentsAsync(
                    v => v.aeronave!.aeronaveId == aeronave._id));
            }
            finally
            {
                await contexto.Aeronaves.DeleteOneAsync(a => a._id == aeronave._id);
            }
        }

        [Fact(DisplayName = "CP-012 · Reservar un asiento ya ocupado se rechaza")]
        [Trait("Prioridad", "Crítica")]
        public void CP012_AsientoOcupado()
        {
            var vuelo = Datos.NuevoTramo("UIO", "GYE", Martes, "09:00:00", "10:00:00");
            var ocupada = Datos.NuevaAsignacion("656f0a000000000000000001", vuelo._id, 3, "CONFIRMADA");
            var reserva = new Reserva { cantidadPasajeros = 1, asientosElegidos = new List<int> { 3 } };

            var errores = ErroresAlElegir(reserva, vuelo, new List<Asignacion> { ocupada });

            Assert.Single(errores);
            Assert.Contains("ya no está disponible", errores[0]);
        }

        [Fact(DisplayName = "CP-012 · El mismo asiento para dos pasajeros se rechaza")]
        [Trait("Prioridad", "Crítica")]
        public void CP012_AsientoRepetido()
        {
            var vuelo = Datos.NuevoTramo("UIO", "GYE", Martes, "09:00:00", "10:00:00");
            var reserva = new Reserva { cantidadPasajeros = 2, asientosElegidos = new List<int> { 4, 4 } };

            var errores = ErroresAlElegir(reserva, vuelo, new List<Asignacion>());

            Assert.Contains(errores, e => e.Contains("elegido para dos pasajeros"));
        }

        [Fact(DisplayName = "CP-013 · Dos solicitudes por el último asiento: solo una lo obtiene")]
        [Trait("Prioridad", "Crítica")]
        public void CP013_SolicitudesConcurrentes()
        {
            var vuelo = Datos.NuevoTramo("UIO", "GYE", Martes, "09:00:00", "10:00:00");
            vuelo.AsientosOcupados = 6;

            // Las dos solicitudes ven el asiento 7 libre al mismo tiempo
            Assert.True(vuelo.PuedeRegistrarOcupacion(1));

            var primera = Datos.NuevaAsignacion("656f0a000000000000000001", vuelo._id, 7, "PENDIENTE");
            var segunda = Datos.NuevaAsignacion("656f0a000000000000000002", vuelo._id, 7, "PENDIENTE");
            var mismoAsiento = new List<Asignacion> { segunda, primera };

            Assert.True(primera.GanaElAsiento(mismoAsiento));
            Assert.False(segunda.GanaElAsiento(mismoAsiento));
            Assert.Single(mismoAsiento, a => a.GanaElAsiento(mismoAsiento));
        }
    }
}
