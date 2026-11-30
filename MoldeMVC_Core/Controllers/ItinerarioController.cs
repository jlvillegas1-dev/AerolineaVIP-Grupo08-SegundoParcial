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
    public class ItinerarioController : Controller
    {
        private readonly AerolineaMongoContext _context;
        private readonly ILogger<ItinerarioController> _logger;

        public ItinerarioController(AerolineaMongoContext context, ILogger<ItinerarioController> logger)
        {
            _context = context;
            _logger = logger;
        }

        // GET: Itinerario
        [AutorizarPermiso("Itinerarios", "Ver")]
        public async Task<IActionResult> Index()
        {
            try
            {
                var itinerarios = await _context.Itinerarios
                    .Find(Builders<Itinerario>.Filter.Empty)
                    .SortBy(i => i.referencia)
                    .ToListAsync();

                return View(itinerarios);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al cargar el listado de itinerarios.");
                TempData["Error"] = "No se pudo cargar el listado de itinerarios.";
                return View(new List<Itinerario>());
            }
        }

        // GET: Itinerario/Details/5
        [AutorizarPermiso("Itinerarios", "Ver")]
        public async Task<IActionResult> Details(string id)
        {
            if (string.IsNullOrEmpty(id) || !ObjectId.TryParse(id, out _))
            {
                return NotFound();
            }

            try
            {
                var itinerarios = await _context.Itinerarios
                    .Find(i => i._id == id)
                    .FirstOrDefaultAsync();

                if (itinerarios == null)
                {
                    return NotFound();
                }

                ViewBag.Vuelos = await DiccionarioVuelosAsync(itinerarios.tramos.Select(t => t.vueloId).ToList());
                return View(itinerarios);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al obtener detalles del itinerario {ItinerarioId}.", id);
                TempData["Error"] = "No se pudieron cargar los detalles del itinerario.";
                return RedirectToAction(nameof(Index));
            }
        }

        // GET: Itinerario/Create
        [AutorizarPermiso("Itinerarios", "Crear")]
        public async Task<IActionResult> Create()
        {
            try
            {
                await CargarEstadosAsync("ACTIVO");
                return View();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al cargar el formulario de creación de itinerario.");
                TempData["Error"] = "No se pudo cargar el formulario de creación de itinerario.";
                return RedirectToAction(nameof(Index));
            }
        }

        // POST: Itinerario/Create
        // To protect from overposting attacks, enable the specific properties you want to bind to.
        // For more details, see http://go.microsoft.com/fwlink/?LinkId=317598.
        [HttpPost]
        [ValidateAntiForgeryToken]
        [AutorizarPermiso("Itinerarios", "Crear")]
        public async Task<IActionResult> Create([Bind("referencia,nombre,estado")] Itinerario itinerarios)
        {
            itinerarios._id = ObjectId.GenerateNewId().ToString();
            itinerarios.tramos = new List<TramoItinerario>();

            ModelState.Remove("_id");
            ModelState.Remove("tramos");

            if (!ModelState.IsValid)
            {
                await CargarEstadosAsync(itinerarios.estado);
                return View(itinerarios);
            }

            try
            {
                itinerarios.referencia = itinerarios.referencia.Trim().ToUpper();
                var referencia = itinerarios.referencia;

                var existeReferencia = await _context.Itinerarios
                    .Find(i => i.referencia == referencia)
                    .AnyAsync();

                if (existeReferencia)
                {
                    ModelState.AddModelError("referencia", "Ya existe un itinerario registrado con esta referencia.");
                    await CargarEstadosAsync(itinerarios.estado);
                    return View(itinerarios);
                }

                var ultimo = await _context.Itinerarios
                    .Find(Builders<Itinerario>.Filter.Empty)
                    .SortByDescending(i => i.idSql)
                    .FirstOrDefaultAsync();

                itinerarios.idSql = ultimo == null ? 1 : ultimo.idSql + 1;

                await _context.Itinerarios.InsertOneAsync(itinerarios);

                return RedirectToAction(nameof(Index));
            }
            catch (MongoWriteException ex)
            {
                _logger.LogError(ex, "Error de base de datos al crear el itinerario.");
                ModelState.AddModelError("", "No se pudo guardar el itinerario. Verifique los datos ingresados.");
                await CargarEstadosAsync(itinerarios.estado);
                return View(itinerarios);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error inesperado al crear el itinerario.");
                ModelState.AddModelError("", "Ocurrió un error inesperado al guardar el itinerario.");
                await CargarEstadosAsync(itinerarios.estado);
                return View(itinerarios);
            }
        }

        // GET: Itinerario/Edit/5
        [AutorizarPermiso("Itinerarios", "Actualizar")]
        public async Task<IActionResult> Edit(string id)
        {
            if (string.IsNullOrEmpty(id) || !ObjectId.TryParse(id, out _))
            {
                return NotFound();
            }

            try
            {
                var itinerarios = await _context.Itinerarios
                    .Find(i => i._id == id)
                    .FirstOrDefaultAsync();

                if (itinerarios == null)
                {
                    return NotFound();
                }

                await CargarEstadosAsync(itinerarios.estado);
                return View(itinerarios);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al cargar el itinerario {ItinerarioId} para edición.", id);
                TempData["Error"] = "No se pudo cargar el itinerario seleccionado.";
                return RedirectToAction(nameof(Index));
            }
        }

        // POST: Itinerario/Edit/5
        // To protect from overposting attacks, enable the specific properties you want to bind to.
        // For more details, see http://go.microsoft.com/fwlink/?LinkId=317598.
        [HttpPost]
        [ValidateAntiForgeryToken]
        [AutorizarPermiso("Itinerarios", "Actualizar")]
        public async Task<IActionResult> Edit(string id, [Bind("_id,referencia,nombre,estado")] Itinerario itinerarios)
        {
            if (string.IsNullOrEmpty(id) || !ObjectId.TryParse(id, out _))
            {
                return NotFound();
            }

            if (id != itinerarios._id)
            {
                return NotFound();
            }

            ModelState.Remove("_id");
            ModelState.Remove("tramos");

            var original = await _context.Itinerarios
                .Find(i => i._id == id)
                .FirstOrDefaultAsync();

            if (original == null)
            {
                return NotFound();
            }

            itinerarios.idSql = original.idSql;
            itinerarios.tramos = original.tramos;

            if (!ModelState.IsValid)
            {
                await CargarEstadosAsync(itinerarios.estado);
                return View(itinerarios);
            }

            try
            {
                itinerarios.referencia = itinerarios.referencia.Trim().ToUpper();
                var referencia = itinerarios.referencia;

                var referenciaUsadaPorOtro = await _context.Itinerarios
                    .Find(i => i.referencia == referencia && i._id != id)
                    .AnyAsync();

                if (referenciaUsadaPorOtro)
                {
                    ModelState.AddModelError("referencia", "Ya existe otro itinerario registrado con esta referencia.");
                    await CargarEstadosAsync(itinerarios.estado);
                    return View(itinerarios);
                }

                var resultado = await _context.Itinerarios
                    .ReplaceOneAsync(i => i._id == id, itinerarios);

                if (resultado.MatchedCount == 0)
                {
                    return NotFound();
                }

                return RedirectToAction(nameof(Index));
            }
            catch (MongoWriteException ex)
            {
                _logger.LogError(ex, "Error de base de datos al actualizar el itinerario {ItinerarioId}.", id);
                ModelState.AddModelError("", "No se pudo actualizar el itinerario. Verifique los datos ingresados.");
                await CargarEstadosAsync(itinerarios.estado);
                return View(itinerarios);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error inesperado al actualizar el itinerario {ItinerarioId}.", id);
                ModelState.AddModelError("", "Ocurrió un error inesperado al actualizar el itinerario.");
                await CargarEstadosAsync(itinerarios.estado);
                return View(itinerarios);
            }
        }

        // GET: Itinerario/Delete/5
        [AutorizarPermiso("Itinerarios", "Eliminar")]
        public async Task<IActionResult> Delete(string id)
        {
            if (string.IsNullOrEmpty(id) || !ObjectId.TryParse(id, out _))
            {
                return NotFound();
            }

            try
            {
                var itinerarios = await _context.Itinerarios
                    .Find(i => i._id == id)
                    .FirstOrDefaultAsync();

                if (itinerarios == null)
                {
                    return NotFound();
                }

                return View(itinerarios);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al cargar el itinerario {ItinerarioId} para eliminación.", id);
                TempData["Error"] = "No se pudo cargar el itinerario seleccionado.";
                return RedirectToAction(nameof(Index));
            }
        }

        // POST: Itinerario/Delete/5
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        [AutorizarPermiso("Itinerarios", "Eliminar")]
        public async Task<IActionResult> DeleteConfirmed(string id)
        {
            if (string.IsNullOrEmpty(id) || !ObjectId.TryParse(id, out _))
            {
                return NotFound();
            }

            try
            {
                var itinerarios = await _context.Itinerarios
                    .Find(i => i._id == id)
                    .FirstOrDefaultAsync();

                if (itinerarios == null)
                {
                    return NotFound();
                }

                if (itinerarios.tramos.Count > 0)
                {
                    ModelState.AddModelError("", "No se puede eliminar el itinerario porque tiene tramos. Elimine primero sus tramos.");
                    return View(itinerarios);
                }

                var resultado = await _context.Itinerarios
                    .DeleteOneAsync(i => i._id == id);

                if (resultado.DeletedCount == 0)
                {
                    return NotFound();
                }

                return RedirectToAction(nameof(Index));
            }
            catch (MongoWriteException ex)
            {
                _logger.LogError(ex, "Error de base de datos al eliminar el itinerario {ItinerarioId}.", id);
                TempData["Error"] = "No se pudo eliminar el itinerario. Verifique que no tenga registros asociados.";
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error inesperado al eliminar el itinerario {ItinerarioId}.", id);
                TempData["Error"] = "Ocurrió un error inesperado al eliminar el itinerario.";
            }

            return RedirectToAction(nameof(Index));
        }

        private async Task CargarEstadosAsync(string estado)
        {
            var estados = await _context.Catalogos
                .Find(c => c.tipo == "EstadoItinerario")
                .ToListAsync();

            ViewData["estado"] = new SelectList(estados, "codigo", "descripcion", estado);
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