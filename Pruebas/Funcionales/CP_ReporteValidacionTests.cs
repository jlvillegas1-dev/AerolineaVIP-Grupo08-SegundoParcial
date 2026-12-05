using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using MongoDB.Driver;
using MoldeMVC_Core.Controllers;
using MoldeMVC_Core.Models;

namespace Pruebas.Funcionales
{
    // CP-025 y CP-027 · Reporte de ocupación y validación en el servidor
    [Collection("Base de datos")]
    public class CP_ReporteValidacionTests
    {
        [Fact(DisplayName = "CP-025 · La ocupación del reporte coincide con los asientos registrados")]
        [Trait("Prioridad", "Media")]
        public void CP025_ReporteDeOcupacion()
        {
            var vuelos = Datos.VuelosGalapagos(new DateTime(2027, 1, 3));
            var asignaciones = new List<Asignacion>
            {
                Datos.NuevaAsignacion("656f0a000000000000000001", vuelos[0]._id, 1, "CONFIRMADA"),
                Datos.NuevaAsignacion("656f0a000000000000000002", vuelos[0]._id, 2, "CONFIRMADA"),
                Datos.NuevaAsignacion("656f0a000000000000000003", vuelos[0]._id, 3, "PENDIENTE"),
                Datos.NuevaAsignacion("656f0a000000000000000004", vuelos[1]._id, 1, "CONFIRMADA")
            };

            Vuelo.CalcularOcupacion(vuelos, asignaciones);

            Assert.Equal(3, vuelos[0].AsientosOcupados);
            Assert.Equal(42.86, Math.Round(vuelos[0].PorcentajeOcupacion, 2));
            Assert.Equal(1, vuelos[1].AsientosOcupados);
            Assert.Equal(0.0, vuelos[3].PorcentajeOcupacion);
        }

        [Fact(DisplayName = "CP-027 · El servidor rechaza un código IATA inválido")]
        [Trait("Prioridad", "Crítica")]
        public async Task CP027_AeropuertoInvalido()
        {
            var contexto = Entorno.ContextoMongo();
            var controlador = new AeropuertoController(contexto, NullLogger<AeropuertoController>.Instance);
            Entorno.ActivarValidacion(controlador);
            var aeropuerto = new Aeropuerto
            {
                codigoIATA = "Q1",
                nombre = "Aeropuerto de prueba",
                localidad = "Quito",
                activo = true
            };

            controlador.TryValidateModel(aeropuerto);
            var resultado = await controlador.Create(aeropuerto);

            Assert.IsType<ViewResult>(resultado);
            Assert.Contains("El código IATA debe tener 3 letras.",
                Entorno.Errores(controlador.ModelState, "codigoIATA"));
            Assert.Equal(0L, await contexto.Aeropuertos.CountDocumentsAsync(a => a.codigoIATA == "Q1"));
        }

        [Fact(DisplayName = "CP-027 · El servidor rechaza un vuelo en un día que su frecuencia no opera")]
        [Trait("Prioridad", "Crítica")]
        public async Task CP027_VueloEnDiaInvalido()
        {
            var contexto = Entorno.ContextoMongo();
            var ruta = await contexto.Rutas.Find(r => r.activa).FirstAsync();
            var frecuencia = ruta.frecuencias.First(f => f.activa);
            var fecha = new DateTime(2027, 3, 1);
            fecha = fecha.AddDays((frecuencia.diaSemana - Vuelo.DiaSemana(fecha) + 8) % 7);

            var controlador = new VueloController(contexto, NullLogger<VueloController>.Instance);
            var formulario = new Vuelo
            {
                frecuenciaIdSql = frecuencia.idSql,
                fechaOperacion = fecha,
                estado = "PROGRAMADO"
            };

            var resultado = await controlador.Create(formulario);

            Assert.IsType<ViewResult>(resultado);
            Assert.Contains(Entorno.Errores(controlador.ModelState, "fechaOperacion"),
                e => e.Contains("pero esta frecuencia opera"));
            Assert.Equal(0L, await contexto.Vuelos.CountDocumentsAsync(
                v => v.frecuencia.idSql == frecuencia.idSql && v.fechaOperacion == fecha));
        }
    }
}
