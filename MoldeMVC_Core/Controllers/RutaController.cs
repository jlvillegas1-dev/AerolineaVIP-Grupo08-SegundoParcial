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
    public class RutaController : Controller
    {
        private readonly AerolineaMongoContext _context;
        private readonly ILogger<RutaController> _logger;

        public RutaController(AerolineaMongoContext context, ILogger<RutaController> logger)
        {
            _context = context;
            _logger = logger;
        }

        // GET: Ruta
        [AutorizarPermiso("Rutas", "Ver")]
        public async Task<IActionResult> Index()
        {
            try
            {
                var rutas = await _context.Rutas
                    .Find(Builders<Ruta>.Filter.Empty)
                    .SortBy(r => r.idSql)
                    .ToListAsync();

                return View(rutas);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al cargar el listado de rutas.");
                TempData["Error"] = "No se pudo cargar el listado de rutas.";
                return View(new List<Ruta>());
            }
        }

        // GET: Ruta/Details/5
        [AutorizarPermiso("Rutas", "Ver")]
        public async Task<IActionResult> Details(string id)
        {
            if (string.IsNullOrEmpty(id) || !ObjectId.TryParse(id, out _))
            {
                return NotFound();
            }

            try
            {
                var rutas = await _context.Rutas
                    .Find(r => r._id == id)
                    .FirstOrDefaultAsync();

                if (rutas == null)
                {
                    return NotFound();
                }

                return View(rutas);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al obtener detalles de la ruta {RutaId}.", id);
                TempData["Error"] = "No se pudieron cargar los detalles de la ruta.";
                return RedirectToAction(nameof(Index));
            }
        }

        // GET: Ruta/Create
        [AutorizarPermiso("Rutas", "Crear")]
        public async Task<IActionResult> Create()
        {
            try
            {
                await CargarListasAsync("", "");
                return View();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al cargar el formulario de creación de ruta.");
                TempData["Error"] = "No se pudo cargar el formulario de creación de ruta.";
                return RedirectToAction(nameof(Index));
            }
        }

        // POST: Ruta/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        [AutorizarPermiso("Rutas", "Crear")]
        public async Task<IActionResult> Create([Bind("origen,destino,tarifaReferencial,activa")] Ruta rutas)
        {
            rutas._id = ObjectId.GenerateNewId().ToString();

            ModelState.Remove("_id");
            ModelState.Remove("origen.codigoIATA");
            ModelState.Remove("origen.nombre");
            ModelState.Remove("origen.localidad");
            ModelState.Remove("destino.codigoIATA");
            ModelState.Remove("destino.nombre");
            ModelState.Remove("destino.localidad");
            ModelState.Remove("frecuencias");

            var origenId = rutas.origen == null ? "" : rutas.origen.aeropuertoId;
            var destinoId = rutas.destino == null ? "" : rutas.destino.aeropuertoId;

            if (!ModelState.IsValid)
            {
                await CargarListasAsync(origenId, destinoId);
                return View(rutas);
            }

            try
            {
                var origen = await _context.Aeropuertos
                    .Find(a => a._id == origenId)
                    .FirstOrDefaultAsync();

                var destino = await _context.Aeropuertos
                    .Find(a => a._id == destinoId)
                    .FirstOrDefaultAsync();

                if (origen == null)
                {
                    ModelState.AddModelError("origen.aeropuertoId", "Seleccione un aeropuerto de origen válido.");
                }

                if (destino == null)
                {
                    ModelState.AddModelError("destino.aeropuertoId", "Seleccione un aeropuerto de destino válido.");
                }

                if (origen == null || destino == null)
                {
                    await CargarListasAsync(origenId, destinoId);
                    return View(rutas);
                }

                if (origenId == destinoId)
                {
                    ModelState.AddModelError("destino.aeropuertoId", "El destino debe ser distinto del origen.");
                    await CargarListasAsync(origenId, destinoId);
                    return View(rutas);
                }

                var existeRuta = await _context.Rutas
                    .Find(r => r.origen.aeropuertoId == origenId && r.destino.aeropuertoId == destinoId)
                    .AnyAsync();

                if (existeRuta)
                {
                    ModelState.AddModelError("", "Ya existe una ruta registrada de " + origen.localidad + " a " + destino.localidad + ".");
                    await CargarListasAsync(origenId, destinoId);
                    return View(rutas);
                }

                var ultima = await _context.Rutas
                    .Find(Builders<Ruta>.Filter.Empty)
                    .SortByDescending(r => r.idSql)
                    .FirstOrDefaultAsync();

                rutas.idSql = ultima == null ? 1 : ultima.idSql + 1;
                rutas.origen = new AeropuertoResumen { aeropuertoId = origen._id, codigoIATA = origen.codigoIATA, nombre = origen.nombre, localidad = origen.localidad };
                rutas.destino = new AeropuertoResumen { aeropuertoId = destino._id, codigoIATA = destino.codigoIATA, nombre = destino.nombre, localidad = destino.localidad };
                rutas.frecuencias = new List<FrecuenciaRuta>();

                await _context.Rutas.InsertOneAsync(rutas);

                return RedirectToAction(nameof(Index));
            }
            catch (MongoWriteException ex)
            {
                _logger.LogError(ex, "Error de base de datos al crear la ruta.");
                ModelState.AddModelError("", "No se pudo guardar la ruta. Verifique los datos ingresados.");
                await CargarListasAsync(origenId, destinoId);
                return View(rutas);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error inesperado al crear la ruta.");
                ModelState.AddModelError("", "Ocurrió un error inesperado al guardar la ruta.");
                await CargarListasAsync(origenId, destinoId);
                return View(rutas);
            }
        }

        // GET: Ruta/Edit/5
        [AutorizarPermiso("Rutas", "Actualizar")]
        public async Task<IActionResult> Edit(string id)
        {
            if (string.IsNullOrEmpty(id) || !ObjectId.TryParse(id, out _))
            {
                return NotFound();
            }

            try
            {
                var rutas = await _context.Rutas
                    .Find(r => r._id == id)
                    .FirstOrDefaultAsync();

                if (rutas == null)
                {
                    return NotFound();
                }

                return View(rutas);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al cargar la ruta {RutaId} para edición.", id);
                TempData["Error"] = "No se pudo cargar la ruta seleccionada.";
                return RedirectToAction(nameof(Index));
            }
        }

        // POST: Ruta/Edit/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        [AutorizarPermiso("Rutas", "Actualizar")]
        public async Task<IActionResult> Edit(string id, [Bind("_id,tarifaReferencial,activa")] Ruta rutas)
        {
            if (string.IsNullOrEmpty(id) || !ObjectId.TryParse(id, out _))
            {
                return NotFound();
            }

            if (id != rutas._id)
            {
                return NotFound();
            }

            ModelState.Remove("_id");
            ModelState.Remove("origen");
            ModelState.Remove("destino");
            ModelState.Remove("frecuencias");

            var original = await _context.Rutas
                .Find(r => r._id == id)
                .FirstOrDefaultAsync();

            if (original == null)
            {
                return NotFound();
            }

            rutas.idSql = original.idSql;
            rutas.origen = original.origen;
            rutas.destino = original.destino;
            rutas.frecuencias = original.frecuencias;

            if (!ModelState.IsValid)
            {
                return View(rutas);
            }

            try
            {
                var resultado = await _context.Rutas
                    .ReplaceOneAsync(r => r._id == id, rutas);

                if (resultado.MatchedCount == 0)
                {
                    return NotFound();
                }

                if (original.tarifaReferencial != rutas.tarifaReferencial)
                {
                    var hoy = DateTime.Today;
                    var vuelos = await _context.Vuelos
                        .Find(v => v.ruta.rutaId == id && v.fechaOperacion >= hoy)
                        .ToListAsync();

                    foreach (var vuelo in vuelos)
                    {
                        var vueloId = vuelo._id;
                        vuelo.ruta.tarifaReferencial = rutas.tarifaReferencial;
                        await _context.Vuelos.ReplaceOneAsync(v => v._id == vueloId, vuelo);
                    }
                }

                return RedirectToAction(nameof(Index));
            }
            catch (MongoWriteException ex)
            {
                _logger.LogError(ex, "Error de base de datos al actualizar la ruta {RutaId}.", id);
                ModelState.AddModelError("", "No se pudo actualizar la ruta. Verifique los datos ingresados.");
                return View(rutas);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error inesperado al actualizar la ruta {RutaId}.", id);
                ModelState.AddModelError("", "Ocurrió un error inesperado al actualizar la ruta.");
                return View(rutas);
            }
        }

        // GET: Ruta/Delete/5
        [AutorizarPermiso("Rutas", "Eliminar")]
        public async Task<IActionResult> Delete(string id)
        {
            if (string.IsNullOrEmpty(id) || !ObjectId.TryParse(id, out _))
            {
                return NotFound();
            }

            try
            {
                var rutas = await _context.Rutas
                    .Find(r => r._id == id)
                    .FirstOrDefaultAsync();

                if (rutas == null)
                {
                    return NotFound();
                }

                return View(rutas);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al cargar la ruta {RutaId} para eliminación.", id);
                TempData["Error"] = "No se pudo cargar la ruta seleccionada.";
                return RedirectToAction(nameof(Index));
            }
        }

        // POST: Ruta/Delete/5
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        [AutorizarPermiso("Rutas", "Eliminar")]
        public async Task<IActionResult> DeleteConfirmed(string id)
        {
            if (string.IsNullOrEmpty(id) || !ObjectId.TryParse(id, out _))
            {
                return NotFound();
            }

            try
            {
                var tieneVuelos = await _context.Vuelos
                    .Find(v => v.ruta.rutaId == id)
                    .AnyAsync();

                if (tieneVuelos)
                {
                    var rutas = await _context.Rutas
                        .Find(r => r._id == id)
                        .FirstOrDefaultAsync();

                    if (rutas == null)
                    {
                        return NotFound();
                    }

                    ModelState.AddModelError("", "No se puede eliminar la ruta porque tiene vuelos programados.");
                    return View(rutas);
                }

                var resultado = await _context.Rutas
                    .DeleteOneAsync(r => r._id == id);

                if (resultado.DeletedCount == 0)
                {
                    return NotFound();
                }

                return RedirectToAction(nameof(Index));
            }
            catch (MongoWriteException ex)
            {
                _logger.LogError(ex, "Error de base de datos al eliminar la ruta {RutaId}.", id);
                TempData["Error"] = "No se pudo eliminar la ruta. Verifique que no tenga registros asociados.";
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error inesperado al eliminar la ruta {RutaId}.", id);
                TempData["Error"] = "Ocurrió un error inesperado al eliminar la ruta.";
            }

            return RedirectToAction(nameof(Index));
        }

        private async Task CargarListasAsync(string origen, string destino)
        {
            var aeropuertos = await _context.Aeropuertos
                .Find(a => a.activo)
                .SortBy(a => a.codigoIATA)
                .ToListAsync();

            var listaOrigen = new List<SelectListItem>();
            var listaDestino = new List<SelectListItem>();

            foreach (var item in aeropuertos)
            {
                listaOrigen.Add(new SelectListItem(item.codigoIATA + " · " + item.localidad, item._id, item._id == origen));
                listaDestino.Add(new SelectListItem(item.codigoIATA + " · " + item.localidad, item._id, item._id == destino));
            }

            ViewData["origen"] = listaOrigen;
            ViewData["destino"] = listaDestino;
        }
    }
}
