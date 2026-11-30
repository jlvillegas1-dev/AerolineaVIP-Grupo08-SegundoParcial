using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using MongoDB.Bson;
using MongoDB.Driver;
using MoldeMVC_Core.Data;
using MoldeMVC_Core.Models;
using Microsoft.AspNetCore.Authorization;
using MoldeMVC_Core.Filters;

namespace MoldeMVC_Core.Controllers
{
    [Authorize]
    public class TramoItinerarioController : Controller
    {
        private readonly AerolineaMongoContext _context;
        private readonly ILogger<TramoItinerarioController> _logger;

        public TramoItinerarioController(AerolineaMongoContext context, ILogger<TramoItinerarioController> logger)
        {
            _context = context;
            _logger = logger;
        }

        // GET: TramoItinerario
        [AutorizarPermiso("Tramos", "Ver")]
        public async Task<IActionResult> Index()
        {
            try
            {
                var itinerarios = await _context.Itinerarios
                    .Find(Builders<Itinerario>.Filter.Empty)
                    .SortByDescending(i => i.referencia)
                    .ToListAsync();

                var vueloIds = new List<string>();

                foreach (var itinerario in itinerarios)
                {
                    foreach (var tramo in itinerario.tramos)
                    {
                        if (!vueloIds.Contains(tramo.vueloId))
                        {
                            vueloIds.Add(tramo.vueloId);
                        }
                    }
                }

                ViewBag.Vuelos = await DiccionarioVuelosAsync(vueloIds);

                return View(itinerarios);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al cargar el listado de tramos.");
                TempData["Error"] = "No se pudo cargar el listado de tramos.";
                return View(new List<Itinerario>());
            }
        }

        // GET: TramoItinerario/Details/5
        [AutorizarPermiso("Tramos", "Ver")]
        public async Task<IActionResult> Details(string id, int tramo)
        {
            if (string.IsNullOrEmpty(id) || !ObjectId.TryParse(id, out _))
            {
                return NotFound();
            }

            try
            {
                var itinerario = await _context.Itinerarios
                    .Find(i => i._id == id)
                    .FirstOrDefaultAsync();

                if (itinerario == null)
                {
                    return NotFound();
                }

                var tramoItinerario = itinerario.tramos.FirstOrDefault(t => t.idSql == tramo);

                if (tramoItinerario == null)
                {
                    return NotFound();
                }

                await CargarDetalleAsync(itinerario, tramoItinerario);
                return View(tramoItinerario);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al obtener detalles del tramo del itinerario {ItinerarioId}.", id);
                TempData["Error"] = "No se pudieron cargar los detalles del tramo.";
                return RedirectToAction(nameof(Index));
            }
        }

        // GET: TramoItinerario/Create
        [AutorizarPermiso("Tramos", "Crear")]
        public async Task<IActionResult> Create()
        {
            try
            {
                await CargarListasAsync("", "");
                return View();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al cargar el formulario de creación de tramo.");
                TempData["Error"] = "No se pudo cargar el formulario de creación de tramo.";
                return RedirectToAction(nameof(Index));
            }
        }

        // POST: TramoItinerario/Create
        // To protect from overposting attacks, enable the specific properties you want to bind to.
        // For more details, see http://go.microsoft.com/fwlink/?LinkId=317598.
        [HttpPost]
        [ValidateAntiForgeryToken]
        [AutorizarPermiso("Tramos", "Crear")]
        public async Task<IActionResult> Create(string? itinerarioId, [Bind("orden,vueloId")] TramoItinerario tramoItinerario)
        {
            if (string.IsNullOrEmpty(itinerarioId) || !ObjectId.TryParse(itinerarioId, out _))
            {
                ModelState.AddModelError("itinerarioId", "Seleccione el itinerario.");
            }

            if (!ModelState.IsValid)
            {
                await CargarListasAsync(itinerarioId, tramoItinerario.vueloId);
                return View(tramoItinerario);
            }

            try
            {
                var itinerario = await _context.Itinerarios
                    .Find(i => i._id == itinerarioId)
                    .FirstOrDefaultAsync();

                if (itinerario == null)
                {
                    ModelState.AddModelError("itinerarioId", "Seleccione el itinerario.");
                    await CargarListasAsync(itinerarioId, tramoItinerario.vueloId);
                    return View(tramoItinerario);
                }

                await ValidarTramoAsync(itinerario, tramoItinerario, 0);

                if (!ModelState.IsValid)
                {
                    await CargarListasAsync(itinerarioId, tramoItinerario.vueloId);
                    return View(tramoItinerario);
                }

                var itinerarios = await _context.Itinerarios
                    .Find(Builders<Itinerario>.Filter.Empty)
                    .ToListAsync();

                var siguiente = 1;

                foreach (var otro in itinerarios)
                {
                    foreach (var tramo in otro.tramos)
                    {
                        if (tramo.idSql >= siguiente)
                        {
                            siguiente = tramo.idSql + 1;
                        }
                    }
                }

                tramoItinerario.idSql = siguiente;
                itinerario.tramos.Add(tramoItinerario);
                itinerario.tramos = itinerario.tramos.OrderBy(t => t.orden).ToList();

                await _context.Itinerarios.ReplaceOneAsync(i => i._id == itinerarioId, itinerario);

                return RedirectToAction(nameof(Index));
            }
            catch (MongoWriteException ex)
            {
                _logger.LogError(ex, "Error de base de datos al crear el tramo.");
                ModelState.AddModelError("", "No se pudo guardar el tramo. Verifique los datos ingresados.");
                await CargarListasAsync(itinerarioId, tramoItinerario.vueloId);
                return View(tramoItinerario);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error inesperado al crear el tramo.");
                ModelState.AddModelError("", "Ocurrió un error inesperado al guardar el tramo.");
                await CargarListasAsync(itinerarioId, tramoItinerario.vueloId);
                return View(tramoItinerario);
            }
        }

        // GET: TramoItinerario/Edit/5
        [AutorizarPermiso("Tramos", "Actualizar")]
        public async Task<IActionResult> Edit(string id, int tramo)
        {
            if (string.IsNullOrEmpty(id) || !ObjectId.TryParse(id, out _))
            {
                return NotFound();
            }

            try
            {
                var itinerario = await _context.Itinerarios
                    .Find(i => i._id == id)
                    .FirstOrDefaultAsync();

                if (itinerario == null)
                {
                    return NotFound();
                }

                var tramoItinerario = itinerario.tramos.FirstOrDefault(t => t.idSql == tramo);

                if (tramoItinerario == null)
                {
                    return NotFound();
                }

                ViewBag.Itinerario = itinerario;
                await CargarListasAsync(id, tramoItinerario.vueloId);
                return View(tramoItinerario);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al cargar el tramo del itinerario {ItinerarioId} para edición.", id);
                TempData["Error"] = "No se pudo cargar el tramo seleccionado.";
                return RedirectToAction(nameof(Index));
            }
        }

        // POST: TramoItinerario/Edit/5
        // To protect from overposting attacks, enable the specific properties you want to bind to.
        // For more details, see http://go.microsoft.com/fwlink/?LinkId=317598.
        // POST: TramoItinerario/Edit/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        [AutorizarPermiso("Tramos", "Actualizar")]
        public async Task<IActionResult> Edit(string id, int tramo, [Bind("idSql,orden,vueloId")] TramoItinerario tramoItinerario)
        {
            if (string.IsNullOrEmpty(id) || !ObjectId.TryParse(id, out _))
            {
                return NotFound();
            }

            if (tramo != tramoItinerario.idSql)
            {
                return NotFound();
            }

            var itinerario = await _context.Itinerarios
                .Find(i => i._id == id)
                .FirstOrDefaultAsync();

            if (itinerario == null)
            {
                return NotFound();
            }

            var actual = itinerario.tramos.FirstOrDefault(t => t.idSql == tramo);

            if (actual == null)
            {
                return NotFound();
            }

            ViewBag.Itinerario = itinerario;

            if (!ModelState.IsValid)
            {
                await CargarListasAsync(id, tramoItinerario.vueloId);
                return View(tramoItinerario);
            }

            try
            {
                await ValidarTramoAsync(itinerario, tramoItinerario, tramo);

                if (!ModelState.IsValid)
                {
                    await CargarListasAsync(id, tramoItinerario.vueloId);
                    return View(tramoItinerario);
                }

                actual.orden = tramoItinerario.orden;
                actual.vueloId = tramoItinerario.vueloId;
                itinerario.tramos = itinerario.tramos.OrderBy(t => t.orden).ToList();

                var resultado = await _context.Itinerarios
                    .ReplaceOneAsync(i => i._id == id, itinerario);

                if (resultado.MatchedCount == 0)
                {
                    return NotFound();
                }

                return RedirectToAction(nameof(Index));
            }
            catch (MongoWriteException ex)
            {
                _logger.LogError(ex, "Error de base de datos al actualizar el tramo del itinerario {ItinerarioId}.", id);
                ModelState.AddModelError("", "No se pudo actualizar el tramo. Verifique los datos ingresados.");
                await CargarListasAsync(id, tramoItinerario.vueloId);
                return View(tramoItinerario);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error inesperado al actualizar el tramo del itinerario {ItinerarioId}.", id);
                ModelState.AddModelError("", "Ocurrió un error inesperado al actualizar el tramo.");
                await CargarListasAsync(id, tramoItinerario.vueloId);
                return View(tramoItinerario);
            }
        }

        // GET: TramoItinerario/Delete/5
        [AutorizarPermiso("Tramos", "Eliminar")]
        public async Task<IActionResult> Delete(string id, int tramo)
        {
            if (string.IsNullOrEmpty(id) || !ObjectId.TryParse(id, out _))
            {
                return NotFound();
            }

            try
            {
                var itinerario = await _context.Itinerarios
                    .Find(i => i._id == id)
                    .FirstOrDefaultAsync();

                if (itinerario == null)
                {
                    return NotFound();
                }

                var tramoItinerario = itinerario.tramos.FirstOrDefault(t => t.idSql == tramo);

                if (tramoItinerario == null)
                {
                    return NotFound();
                }

                await CargarDetalleAsync(itinerario, tramoItinerario);
                return View(tramoItinerario);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al cargar el tramo del itinerario {ItinerarioId} para eliminación.", id);
                TempData["Error"] = "No se pudo cargar el tramo seleccionado.";
                return RedirectToAction(nameof(Index));
            }
        }

        // POST: TramoItinerario/Delete/5
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        [AutorizarPermiso("Tramos", "Eliminar")]
        public async Task<IActionResult> DeleteConfirmed(string id, int tramo)
        {
            if (string.IsNullOrEmpty(id) || !ObjectId.TryParse(id, out _))
            {
                return NotFound();
            }

            try
            {
                var itinerario = await _context.Itinerarios
                    .Find(i => i._id == id)
                    .FirstOrDefaultAsync();

                if (itinerario == null)
                {
                    return NotFound();
                }

                var tramoItinerario = itinerario.tramos.FirstOrDefault(t => t.idSql == tramo);

                if (tramoItinerario == null)
                {
                    return NotFound();
                }

                var intermedio = itinerario.tramos.Any(t => t.orden < tramoItinerario.orden) && itinerario.tramos.Any(t => t.orden > tramoItinerario.orden);

                if (intermedio)
                {
                    ModelState.AddModelError("", "No se puede eliminar un tramo intermedio. Primero elimine los tramos que van después.");
                    await CargarDetalleAsync(itinerario, tramoItinerario);
                    return View(tramoItinerario);
                }

                itinerario.tramos.Remove(tramoItinerario);

                var resultado = await _context.Itinerarios
                    .ReplaceOneAsync(i => i._id == id, itinerario);

                if (resultado.MatchedCount == 0)
                {
                    return NotFound();
                }

                return RedirectToAction(nameof(Index));
            }
            catch (MongoWriteException ex)
            {
                _logger.LogError(ex, "Error de base de datos al eliminar el tramo del itinerario {ItinerarioId}.", id);
                TempData["Error"] = "No se pudo eliminar el tramo. Verifique que no tenga registros asociados.";
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error inesperado al eliminar el tramo del itinerario {ItinerarioId}.", id);
                TempData["Error"] = "Ocurrió un error inesperado al eliminar el tramo.";
            }

            return RedirectToAction(nameof(Index));
        }

        private async Task ValidarTramoAsync(Itinerario itinerario, TramoItinerario tramo, int idSqlActual)
        {
            if (string.IsNullOrEmpty(tramo.vueloId) || !ObjectId.TryParse(tramo.vueloId, out _))
            {
                ModelState.AddModelError("vueloId", "Seleccione un vuelo válido.");
                return;
            }

            var vueloId = tramo.vueloId;
            var vuelo = await _context.Vuelos
                .Find(v => v._id == vueloId)
                .FirstOrDefaultAsync();

            if (vuelo == null)
            {
                ModelState.AddModelError("vueloId", "Seleccione un vuelo válido.");
                return;
            }

            var otros = itinerario.tramos.Where(t => t.idSql != idSqlActual).ToList();

            if (otros.Any(t => t.orden == tramo.orden))
            {
                ModelState.AddModelError("orden", "Ya existe un tramo con ese orden en el itinerario.");
            }

            if (otros.Any(t => t.vueloId == vueloId))
            {
                ModelState.AddModelError("vueloId", "El vuelo ya es parte de este itinerario.");
            }

            var vuelos = await DiccionarioVuelosAsync(otros.Select(t => t.vueloId).ToList());

            var anterior = otros.FirstOrDefault(t => t.orden == tramo.orden - 1);

            if (anterior != null && vuelos.ContainsKey(anterior.vueloId))
            {
                var vueloAnterior = vuelos[anterior.vueloId];

                if (vueloAnterior.ruta.destino.codigoIATA != vuelo.ruta.origen.codigoIATA || vueloAnterior.Llegada.AddMinutes(60) > vuelo.Salida)
                {
                    ModelState.AddModelError("vueloId", "El tramo debe salir de " + vueloAnterior.ruta.destino.localidad + " al menos 60 minutos después de la llegada del tramo " + anterior.orden + ".");
                }
            }

            var siguiente = otros.FirstOrDefault(t => t.orden == tramo.orden + 1);

            if (siguiente != null && vuelos.ContainsKey(siguiente.vueloId))
            {
                var vueloSiguiente = vuelos[siguiente.vueloId];

                if (vuelo.ruta.destino.codigoIATA != vueloSiguiente.ruta.origen.codigoIATA || vuelo.Llegada.AddMinutes(60) > vueloSiguiente.Salida)
                {
                    ModelState.AddModelError("vueloId", "El tramo debe llegar a " + vueloSiguiente.ruta.origen.localidad + " al menos 60 minutos antes de la salida del tramo " + siguiente.orden + ".");
                }
            }
        }

        private async Task CargarDetalleAsync(Itinerario itinerario, TramoItinerario tramo)
        {
            var vueloId = tramo.vueloId;

            ViewBag.Itinerario = itinerario;
            ViewBag.Vuelo = await _context.Vuelos
                .Find(v => v._id == vueloId)
                .FirstOrDefaultAsync();
        }

        private async Task CargarListasAsync(string? itinerario, string? vuelo)
        {
            var itinerarios = await _context.Itinerarios
                .Find(Builders<Itinerario>.Filter.Empty)
                .SortByDescending(i => i.referencia)
                .ToListAsync();

            var vuelos = await _context.Vuelos
                .Find(Builders<Vuelo>.Filter.Empty)
                .SortByDescending(v => v.fechaOperacion)
                .ThenBy(v => v.frecuencia.horaSalida)
                .ToListAsync();

            var listaItinerarios = new List<SelectListItem>();

            foreach (var item in itinerarios)
            {
                listaItinerarios.Add(new SelectListItem(item.referencia + " · " + item.nombre, item._id, item._id == itinerario));
            }

            var listaVuelos = new List<SelectListItem>();

            foreach (var item in vuelos)
            {
                var texto = item.CodigoTexto + " · " + item.FechaTexto + " · " + item.RutaTexto + " · " + item.HorarioTexto;
                listaVuelos.Add(new SelectListItem(texto, item._id, item._id == vuelo));
            }

            ViewData["itinerario"] = listaItinerarios;
            ViewData["vuelo"] = listaVuelos;
        }

        private async Task<Dictionary<string, Vuelo>> DiccionarioVuelosAsync(List<string> ids)
        {
            var vuelos = await _context.Vuelos
                .Find(v => ids.Contains(v._id))
                .ToListAsync();

            return vuelos.ToDictionary(v => v._id);
        }
    }
}