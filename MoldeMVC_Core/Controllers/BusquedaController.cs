using Microsoft.AspNetCore.Mvc;
using MongoDB.Bson;
using MongoDB.Driver;
using MoldeMVC_Core.Data;
using MoldeMVC_Core.Models;

namespace MoldeMVC_Core.Controllers
{
    public class BusquedaController : Controller
    {
        private readonly AerolineaMongoContext _context;

        public BusquedaController(AerolineaMongoContext context)
        {
            _context = context;
        }

        public async Task<IActionResult> Buscar(string? origen, string? destino, DateTime? fecha, int pasajeros, string? mensaje)
        {
            var rutas = await _context.Rutas.Find(r => r.activa).ToListAsync();
            var aeropuertos = await _context.Aeropuertos.Find(a => a.activo).ToListAsync();
            var dias = Ruta.DiasPorDestino(rutas, origen ?? "");
            var origenElegido = aeropuertos.Any(a => a.codigoIATA == origen) && dias.Count > 0 ? origen : "";

            ViewBag.Aeropuertos = aeropuertos;
            ViewBag.Rutas = rutas;
            ViewBag.Nombres = aeropuertos.ToDictionary(a => a.codigoIATA, a => a.localidad);
            ViewBag.Escalas = Ruta.EscalasPorDestino(rutas);
            ViewBag.Origen = origenElegido;
            ViewBag.Destino = origenElegido != "" && destino != null && dias.ContainsKey(destino) ? destino : "";
            ViewBag.Fecha = fecha == null ? "" : fecha.Value.ToString("yyyy-MM-dd");
            ViewBag.Pasajeros = pasajeros < 1 || pasajeros > 7 ? 1 : pasajeros;
            ViewBag.Mensaje = mensaje;
            return View();
        }

        public async Task<IActionResult> Resultados(string? origen, string? destino, DateTime? fecha, int pasajeros)
        {
            var rutas = await _context.Rutas.Find(r => r.activa).ToListAsync();
            var aeropuertos = await _context.Aeropuertos.Find(a => a.activo).ToListAsync();
            var dias = Ruta.DiasPorDestino(rutas, origen ?? "");
            var nombres = aeropuertos.ToDictionary(a => a.codigoIATA, a => a.localidad);

            if (string.IsNullOrEmpty(origen) || string.IsNullOrEmpty(destino) || !dias.ContainsKey(destino))
            {
                return RedirectToAction(nameof(Buscar), new { origen, mensaje = "Seleccione un origen y un destino válidos." });
            }

            if (fecha == null)
            {
                return RedirectToAction(nameof(Buscar), new { origen, destino, mensaje = "Seleccione una fecha válida." });
            }

            var dia = fecha.Value.Date;

            if (pasajeros < 1 || pasajeros > 7)
            {
                return RedirectToAction(nameof(Buscar), new { origen, destino, fecha = dia.ToString("yyyy-MM-dd"), mensaje = "La cantidad de pasajeros debe estar entre 1 y 7." });
            }

            if (dia.Date < DateTime.Today)
            {
                return RedirectToAction(nameof(Buscar), new { origen, destino, pasajeros, mensaje = "La fecha no puede ser anterior a hoy." });
            }

            await LiberarReservasVencidasAsync();

            var nombreOrigen = nombres.ContainsKey(origen) ? nombres[origen] : origen;
            var nombreDestino = nombres.ContainsKey(destino) ? nombres[destino] : destino;
            string? mensaje = null;

            if (!dias[destino].Contains(Vuelo.DiaSemana(dia)))
            {
                var textoDias = string.Join(", ", dias[destino].Select(d => Vuelo.NombreDia(d).ToLower()));
                mensaje = "La ruta " + nombreOrigen + "–" + nombreDestino + " opera: " + textoDias + ". Elija otra fecha.";
            }

            ViewBag.Origen = origen;
            ViewBag.NombreOrigen = nombreOrigen;
            ViewBag.Destino = destino;
            ViewBag.NombreDestino = nombreDestino;
            ViewBag.Fecha = dia;
            ViewBag.Pasajeros = pasajeros;
            ViewBag.Mensaje = mensaje;

            var fechaDia = dia.Date;
            var vuelos = await _context.Vuelos
                .Find(v => v.fechaOperacion == fechaDia)
                .ToListAsync();

            var vuelosDia = vuelos.ToDictionary(v => v._id);

            var itinerarios = await _context.Itinerarios
                .Find(i => i.estado == "ACTIVO")
                .ToListAsync();

            var itinerariosDia = itinerarios
                .Where(i => i.tramos.Count > 1 && !i.tramos.Any(t => !vuelosDia.ContainsKey(t.vueloId)))
                .ToList();

            var opciones = new List<Itinerario>();

            if (mensaje == null)
            {
                foreach (var itinerario in itinerariosDia)
                {
                    var tramos = itinerario.tramos.OrderBy(t => t.orden).ToList();
                    var vuelosItinerario = tramos.Select(t => vuelosDia[t.vueloId]).ToList();
                    var principal = Vuelo.DestinoPrincipal(vuelosItinerario);

                    if (principal.codigoIATA == destino && vuelosItinerario[0].ruta.origen.codigoIATA == origen && Vuelo.EsIdaYVuelta(vuelosItinerario))
                    {
                        opciones.Add(new Itinerario
                        {
                            _id = itinerario._id,
                            idSql = itinerario.idSql,
                            referencia = itinerario.referencia,
                            nombre = "Ida y vuelta",
                            estado = itinerario.estado,
                            tramos = tramos
                        });
                    }
                }

                var vuelosEnOtrosItinerarios = new List<string>();

                foreach (var itinerario in itinerariosDia)
                {
                    var vuelosItinerario = itinerario.tramos.OrderBy(t => t.orden).Select(t => vuelosDia[t.vueloId]).ToList();

                    if (Vuelo.DestinoPrincipal(vuelosItinerario).codigoIATA != destino && Vuelo.DestinoPrincipal(vuelosItinerario).codigoIATA != origen)
                    {
                        foreach (var tramo in itinerario.tramos)
                        {
                            vuelosEnOtrosItinerarios.Add(tramo.vueloId);
                        }
                    }
                }

                var directos = vuelos
                    .Where(v => v.ruta.origen.codigoIATA == origen && v.ruta.destino.codigoIATA == destino && !vuelosEnOtrosItinerarios.Contains(v._id))
                    .OrderBy(v => v.frecuencia.horaSalida)
                    .ToList();

                foreach (var vuelo in directos)
                {
                    opciones.Add(new Itinerario
                    {
                        _id = vuelo._id,
                        idSql = 0,
                        referencia = vuelo.CodigoTexto,
                        nombre = "Solo ida",
                        estado = vuelo.estado,
                        tramos = new List<TramoItinerario> { new TramoItinerario { idSql = 0, orden = 1, vueloId = vuelo._id } }
                    });
                }
            }

            var asignaciones = await _context.ObtenerAsignacionesQueOcupanAsync(
                Builders<Asignacion>.Filter.In(a => a.vueloId, vuelos.Select(v => v._id)));
            Vuelo.CalcularOcupacion(vuelos, asignaciones);

            opciones = opciones
                .OrderBy(o => vuelosDia[o.tramos[0].vueloId].frecuencia.horaSalida)
                .ThenBy(o => o.tramos.Count)
                .ToList();

            foreach (var opcion in opciones)
            {
                opcion.CalcularOpcion(vuelosDia, pasajeros);
            }

            return View(opciones);
        }

        public async Task<IActionResult> Disponibilidad(string id, int pasajeros)
        {
            var ids = await IdsDeOpcionAsync(id);

            if (ids.Count == 0)
            {
                return NotFound();
            }

            var lista = await VuelosPorIdsAsync(ids);

            if (lista.Count != ids.Count)
            {
                return NotFound();
            }

            await LiberarReservasVencidasAsync();

            await CalcularAsientosAsync(lista);

            var cantidad = pasajeros < 1 || pasajeros > 7 ? 1 : pasajeros;

            ViewBag.Opcion = id;
            ViewBag.Pasajeros = cantidad;
            ViewBag.Suficientes = Vuelo.HayCupoPara(lista, cantidad);
            ViewBag.Destino = Vuelo.DestinoPrincipal(lista).codigoIATA;
            ViewBag.Hora = DateTime.Now.ToString("HH:mm");
            return View(lista);
        }

        private async Task LiberarReservasVencidasAsync()
        {
            var pendientes = await _context.Reservas
                .Find(r => r.estado == "PENDIENTE")
                .ToListAsync();

            foreach (var reserva in pendientes.Where(r => r.Vencida))
            {
                var reservaId = reserva._id;
                reserva.CambiarEstado("EXPIRADA");
                await _context.Reservas.ReplaceOneAsync(r => r._id == reservaId, reserva);

                var asignaciones = await _context.Asignaciones
                    .Find(a => a.reservaId == reservaId && a.estado == "PENDIENTE")
                    .ToListAsync();

                foreach (var asignacion in asignaciones)
                {
                    var asignacionId = asignacion._id;
                    asignacion.estado = "LIBERADA";
                    await _context.Asignaciones.ReplaceOneAsync(a => a._id == asignacionId, asignacion);
                }
            }
        }

        private async Task CalcularAsientosAsync(List<Vuelo> vuelos)
        {
            var ids = vuelos.Select(v => v._id).ToList();
            var asignaciones = await _context.ObtenerAsignacionesQueOcupanAsync(
                Builders<Asignacion>.Filter.In(a => a.vueloId, ids));

            foreach (var vuelo in vuelos)
            {
                Aeronave? aeronave = null;
                if (vuelo.aeronave != null)
                {
                    aeronave = await _context.Aeronaves
                        .Find(a => a._id == vuelo.aeronave.aeronaveId)
                        .FirstOrDefaultAsync();
                }

                vuelo.CalcularAsientos(aeronave, asignaciones);
            }
        }

        private async Task<List<string>> IdsDeOpcionAsync(string id)
        {
            var ids = new List<string>();

            if (string.IsNullOrEmpty(id) || !ObjectId.TryParse(id, out _))
            {
                return ids;
            }

            var itinerario = await _context.Itinerarios
                .Find(i => i._id == id)
                .FirstOrDefaultAsync();

            if (itinerario == null)
            {
                ids.Add(id);
            }
            else
            {
                foreach (var tramo in itinerario.tramos.OrderBy(t => t.orden))
                {
                    ids.Add(tramo.vueloId);
                }
            }

            return ids;
        }

        private async Task<List<Vuelo>> VuelosPorIdsAsync(List<string> ids)
        {
            var lista = new List<Vuelo>();

            foreach (var id in ids)
            {
                var vuelo = await _context.Vuelos
                    .Find(v => v._id == id)
                    .FirstOrDefaultAsync();

                if (vuelo != null)
                {
                    lista.Add(vuelo);
                }
            }

            return lista;
        }
    }
}
