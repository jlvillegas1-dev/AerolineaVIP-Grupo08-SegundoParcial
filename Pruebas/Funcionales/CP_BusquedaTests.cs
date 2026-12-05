using Microsoft.AspNetCore.Mvc;
using MongoDB.Driver;
using MoldeMVC_Core.Controllers;
using MoldeMVC_Core.Models;

namespace Pruebas.Funcionales
{
    // CP-005 a CP-008 · Búsqueda de vuelos, días de operación, horarios e itinerario a Galápagos
    [Collection("Base de datos")]
    public class CP_BusquedaTests
    {
        [Fact(DisplayName = "CP-005 · Las rutas de MongoDB operan los días del enunciado")]
        [Trait("Prioridad", "Alta")]
        public async Task CP005_DiasDeOperacion()
        {
            var contexto = Entorno.ContextoMongo();
            var rutas = await contexto.Rutas.Find(r => r.activa).ToListAsync();

            var dias = Ruta.DiasPorDestino(rutas, "UIO");

            Assert.Equal(new List<int> { 2, 4, 6 }, dias["GYE"]);
            Assert.Equal(new List<int> { 1, 3, 5 }, dias["MEC"]);
            Assert.Equal(new List<int> { 7 }, dias["GPS"]);
        }

        [Fact(DisplayName = "CP-005 · Buscar Quito → Guayaquil muestra los vuelos de esa fecha")]
        [Trait("Prioridad", "Alta")]
        public async Task CP005_BusquedaConResultados()
        {
            var contexto = Entorno.ContextoMongo();
            var hoy = DateTime.Today;
            var vuelo = await contexto.Vuelos
                .Find(v => v.ruta.origen.codigoIATA == "UIO" && v.ruta.destino.codigoIATA == "GYE"
                    && v.frecuencia.diaSemana != 7 && v.fechaOperacion > hoy)
                .SortBy(v => v.fechaOperacion)
                .FirstOrDefaultAsync();

            Assert.True(vuelo != null,
                "No hay vuelos futuros Quito → Guayaquil: use «Generar vuelos» como Administrador.");

            var dia = vuelo.fechaOperacion;
            var fecha = new DateTime(dia.Year, dia.Month, dia.Day);
            var resultado = await new BusquedaController(contexto).Resultados("UIO", "GYE", fecha, 1);

            var opciones = Assert.IsType<List<Itinerario>>(Assert.IsType<ViewResult>(resultado).Model);
            Assert.Contains(opciones, o => o.tramos.Any(t => t.vueloId == vuelo._id));
            Assert.All(opciones, o => Assert.Equal("UIO", o.VuelosOpcion[0].ruta.origen.codigoIATA));
        }

        [Fact(DisplayName = "CP-006 · Quito → Guayaquil un lunes: no se presenta ningún vuelo")]
        [Trait("Prioridad", "Crítica")]
        public async Task CP006_DiaSinOperacion()
        {
            var lunes = DateTime.Today.AddDays(1);
            lunes = lunes.AddDays((8 - Vuelo.DiaSemana(lunes)) % 7);
            var controlador = new BusquedaController(Entorno.ContextoMongo());

            var resultado = await controlador.Resultados("UIO", "GYE", lunes, 1);

            var opciones = Assert.IsType<List<Itinerario>>(Assert.IsType<ViewResult>(resultado).Model);
            Assert.Empty(opciones);
            Assert.Contains("opera", controlador.ViewData["Mensaje"] as string ?? "");
        }

        [Fact(DisplayName = "CP-007 · El vuelo muestra día, hora, origen y destino correctos")]
        [Trait("Prioridad", "Alta")]
        public void CP007_HorarioYSentido()
        {
            var vuelo = Datos.NuevoTramo("UIO", "GYE", new DateTime(2026, 12, 8), "09:00:00", "10:00:00");

            Assert.Equal("Martes", vuelo.DiaTexto);
            Assert.Equal("09:00 - 10:00", vuelo.HorarioTexto);
            Assert.Equal("UIO → GYE", vuelo.RutaTexto);
            Assert.Equal(new DateTime(2026, 12, 8, 9, 0, 0), vuelo.Salida);
            Assert.Equal(new DateTime(2026, 12, 8, 10, 0, 0), vuelo.Llegada);
        }

        [Fact(DisplayName = "CP-008 · Galápagos: los cuatro tramos se muestran en orden")]
        [Trait("Prioridad", "Crítica")]
        public void CP008_GalapagosEnOrden()
        {
            var vuelos = Datos.VuelosGalapagos(new DateTime(2027, 1, 3));
            var itinerario = new Itinerario
            {
                _id = "itinerario-galapagos",
                referencia = "IT-20270103",
                nombre = "Quito – Galápagos – Quito",
                estado = "ACTIVO",
                tramos = new List<TramoItinerario>
                {
                    new TramoItinerario { orden = 3, vueloId = vuelos[2]._id },
                    new TramoItinerario { orden = 1, vueloId = vuelos[0]._id },
                    new TramoItinerario { orden = 4, vueloId = vuelos[3]._id },
                    new TramoItinerario { orden = 2, vueloId = vuelos[1]._id }
                }
            };

            itinerario.CalcularOpcion(vuelos.ToDictionary(v => v._id), 1);

            var origenes = itinerario.VuelosOpcion.Select(v => v.ruta.origen.codigoIATA);
            Assert.Equal("UIO → GYE → GPS → GYE", string.Join(" → ", origenes));
            Assert.Equal("UIO", itinerario.VuelosOpcion[3].ruta.destino.codigoIATA);
            Assert.True(itinerario.IdaYVuelta);
            Assert.Equal("Ida y vuelta · 4 tramos", itinerario.EscalasTexto);
            Assert.True(Itinerario.TramosContinuos(itinerario.VuelosOpcion));
        }

        [Fact(DisplayName = "CP-008 · Los itinerarios de Galápagos guardados en MongoDB están en orden")]
        [Trait("Prioridad", "Crítica")]
        public async Task CP008_GalapagosDesdeMongo()
        {
            var contexto = Entorno.ContextoMongo();
            var todos = await contexto.Itinerarios.Find(Builders<Itinerario>.Filter.Empty).ToListAsync();
            var galapagos = todos
                .Where(i => i.nombre.Contains("Galápagos") && i.tramos.Count == 4)
                .ToList();

            Assert.NotEmpty(galapagos);

            foreach (var itinerario in galapagos)
            {
                var ids = itinerario.tramos.Select(t => t.vueloId).ToList();
                var vuelos = await contexto.Vuelos.Find(v => ids.Contains(v._id)).ToListAsync();

                itinerario.CalcularOpcion(vuelos.ToDictionary(v => v._id), 1);

                var origenes = itinerario.VuelosOpcion.Select(v => v.ruta.origen.codigoIATA);
                Assert.Equal("UIO → GYE → GPS → GYE", string.Join(" → ", origenes));
                Assert.True(Itinerario.TramosContinuos(itinerario.VuelosOpcion));
                Assert.All(itinerario.VuelosOpcion,
                    v => Assert.Equal(7, Vuelo.DiaSemana(v.fechaOperacion)));
            }
        }
    }
}
