using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using MongoDB.Bson;
using MongoDB.Driver;
using MoldeMVC_Core.Data;
using MoldeMVC_Core.Models;
using Microsoft.AspNetCore.Authorization;
using MoldeMVC_Core.Filters;

namespace MoldeMVC_Core.Controllers
{
    [Authorize]
    public class AeropuertoController : Controller
    {
        private readonly AerolineaMongoContext _context;
        private readonly ILogger<AeropuertoController> _logger;

        public AeropuertoController(AerolineaMongoContext context, ILogger<AeropuertoController> logger)
        {
            _context = context;
            _logger = logger;
        }

        // GET: Aeropuerto
        [AutorizarPermiso("Aeropuertos", "Ver")]
        public async Task<IActionResult> Index()
        {
            try
            {
                var aeropuertos = await _context.Aeropuertos
                    .Find(Builders<Aeropuerto>.Filter.Empty)
                    .SortBy(a => a.codigoIATA)
                    .ToListAsync();

                return View(aeropuertos);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al cargar el listado de aeropuertos.");
                TempData["Error"] = "No se pudo cargar el listado de aeropuertos.";
                return View(new List<Aeropuerto>());
            }
        }

        // GET: Aeropuerto/Details/5
        [AutorizarPermiso("Aeropuertos", "Ver")]
        public async Task<IActionResult> Details(string id)
        {
            if (string.IsNullOrEmpty(id) || !ObjectId.TryParse(id, out _))
            {
                return NotFound();
            }

            try
            {
                var aeropuertos = await _context.Aeropuertos
                    .Find(a => a._id == id)
                    .FirstOrDefaultAsync();

                if (aeropuertos == null)
                {
                    return NotFound();
                }

                return View(aeropuertos);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al obtener detalles del aeropuerto {AeropuertoId}.", id);
                TempData["Error"] = "No se pudieron cargar los detalles del aeropuerto.";
                return RedirectToAction(nameof(Index));
            }
        }

        // GET: Aeropuerto/Create
        [AutorizarPermiso("Aeropuertos", "Crear")]
        public async Task<IActionResult> Create()
        {
            ViewBag.CodigosRegistrados = await _context.Aeropuertos
                .Find(Builders<Aeropuerto>.Filter.Empty)
                .SortBy(a => a.codigoIATA)
                .Project(a => a.codigoIATA)
                .ToListAsync();
            return View();
        }

        // POST: Aeropuerto/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        [AutorizarPermiso("Aeropuertos", "Crear")]
        public async Task<IActionResult> Create([Bind("codigoIATA,nombre,localidad,activo")] Aeropuerto aeropuertos)
        {
            aeropuertos._id = ObjectId.GenerateNewId().ToString();

            ModelState.Remove("_id");

            if (!ModelState.IsValid)
            {
                return View(aeropuertos);
            }

            try
            {
                aeropuertos.codigoIATA = aeropuertos.codigoIATA.Trim().ToUpper();
                aeropuertos.nombre = aeropuertos.nombre.Trim();
                aeropuertos.localidad = aeropuertos.localidad.Trim();
                var codigo = aeropuertos.codigoIATA;

                var existeCodigo = await _context.Aeropuertos
                    .Find(a => a.codigoIATA == codigo)
                    .AnyAsync();

                if (existeCodigo)
                {
                    ModelState.AddModelError("codigoIATA", "Ya existe un aeropuerto registrado con este código IATA.");
                    return View(aeropuertos);
                }

                var ultimo = await _context.Aeropuertos
                    .Find(Builders<Aeropuerto>.Filter.Empty)
                    .SortByDescending(a => a.idSql)
                    .FirstOrDefaultAsync();

                aeropuertos.idSql = ultimo == null ? 1 : ultimo.idSql + 1;

                await _context.Aeropuertos.InsertOneAsync(aeropuertos);

                return RedirectToAction(nameof(Index));
            }
            catch (MongoWriteException ex)
            {
                _logger.LogError(ex, "Error de base de datos al crear el aeropuerto.");
                ModelState.AddModelError("", "No se pudo guardar el aeropuerto. Verifique los datos ingresados.");
                return View(aeropuertos);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error inesperado al crear el aeropuerto.");
                ModelState.AddModelError("", "Ocurrió un error inesperado al guardar el aeropuerto.");
                return View(aeropuertos);
            }
        }

        // GET: Aeropuerto/Edit/5
        [AutorizarPermiso("Aeropuertos", "Actualizar")]
        public async Task<IActionResult> Edit(string id)
        {
            if (string.IsNullOrEmpty(id) || !ObjectId.TryParse(id, out _))
            {
                return NotFound();
            }

            try
            {
                var aeropuertos = await _context.Aeropuertos
                    .Find(a => a._id == id)
                    .FirstOrDefaultAsync();

                if (aeropuertos == null)
                {
                    return NotFound();
                }

                return View(aeropuertos);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al cargar el aeropuerto {AeropuertoId} para edición.", id);
                TempData["Error"] = "No se pudo cargar el aeropuerto seleccionado.";
                return RedirectToAction(nameof(Index));
            }
        }

        // POST: Aeropuerto/Edit/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        [AutorizarPermiso("Aeropuertos", "Actualizar")]
        public async Task<IActionResult> Edit(string id, [Bind("_id,codigoIATA,nombre,localidad,activo")] Aeropuerto aeropuertos)
        {
            if (string.IsNullOrEmpty(id) || !ObjectId.TryParse(id, out _))
            {
                return NotFound();
            }

            if (id != aeropuertos._id)
            {
                return NotFound();
            }

            ModelState.Remove("_id");

            var original = await _context.Aeropuertos
                .Find(a => a._id == id)
                .FirstOrDefaultAsync();

            if (original == null)
            {
                return NotFound();
            }

            aeropuertos.idSql = original.idSql;

            if (!ModelState.IsValid)
            {
                return View(aeropuertos);
            }

            try
            {
                aeropuertos.codigoIATA = aeropuertos.codigoIATA.Trim().ToUpper();
                aeropuertos.nombre = aeropuertos.nombre.Trim();
                aeropuertos.localidad = aeropuertos.localidad.Trim();
                var codigo = aeropuertos.codigoIATA;

                var codigoUsadoPorOtro = await _context.Aeropuertos
                    .Find(a => a.codigoIATA == codigo && a._id != id)
                    .AnyAsync();

                if (codigoUsadoPorOtro)
                {
                    ModelState.AddModelError("codigoIATA", "Ya existe otro aeropuerto registrado con este código IATA.");
                    return View(aeropuertos);
                }

                var resultado = await _context.Aeropuertos
                    .ReplaceOneAsync(a => a._id == id, aeropuertos);

                if (resultado.MatchedCount == 0)
                {
                    return NotFound();
                }

                if (original.codigoIATA != aeropuertos.codigoIATA || original.nombre != aeropuertos.nombre || original.localidad != aeropuertos.localidad)
                {
                    var rutas = await _context.Rutas
                        .Find(r => r.origen.aeropuertoId == id || r.destino.aeropuertoId == id)
                        .ToListAsync();

                    foreach (var ruta in rutas)
                    {
                        var rutaId = ruta._id;

                        if (ruta.origen.aeropuertoId == id)
                        {
                            ruta.origen.codigoIATA = aeropuertos.codigoIATA;
                            ruta.origen.nombre = aeropuertos.nombre;
                            ruta.origen.localidad = aeropuertos.localidad;
                        }

                        if (ruta.destino.aeropuertoId == id)
                        {
                            ruta.destino.codigoIATA = aeropuertos.codigoIATA;
                            ruta.destino.nombre = aeropuertos.nombre;
                            ruta.destino.localidad = aeropuertos.localidad;
                        }

                        await _context.Rutas.ReplaceOneAsync(r => r._id == rutaId, ruta);
                    }

                    var vuelos = await _context.Vuelos
                        .Find(v => v.ruta.origen.aeropuertoId == id || v.ruta.destino.aeropuertoId == id)
                        .ToListAsync();

                    foreach (var vuelo in vuelos)
                    {
                        var vueloId = vuelo._id;

                        if (vuelo.ruta.origen.aeropuertoId == id)
                        {
                            vuelo.ruta.origen.codigoIATA = aeropuertos.codigoIATA;
                            vuelo.ruta.origen.nombre = aeropuertos.nombre;
                            vuelo.ruta.origen.localidad = aeropuertos.localidad;
                        }

                        if (vuelo.ruta.destino.aeropuertoId == id)
                        {
                            vuelo.ruta.destino.codigoIATA = aeropuertos.codigoIATA;
                            vuelo.ruta.destino.nombre = aeropuertos.nombre;
                            vuelo.ruta.destino.localidad = aeropuertos.localidad;
                        }

                        await _context.Vuelos.ReplaceOneAsync(v => v._id == vueloId, vuelo);
                    }
                }

                return RedirectToAction(nameof(Index));
            }
            catch (MongoWriteException ex)
            {
                _logger.LogError(ex, "Error de base de datos al actualizar el aeropuerto {AeropuertoId}.", id);
                ModelState.AddModelError("", "No se pudo actualizar el aeropuerto. Verifique los datos ingresados.");
                return View(aeropuertos);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error inesperado al actualizar el aeropuerto {AeropuertoId}.", id);
                ModelState.AddModelError("", "Ocurrió un error inesperado al actualizar el aeropuerto.");
                return View(aeropuertos);
            }
        }

        // GET: Aeropuerto/Delete/5
        [AutorizarPermiso("Aeropuertos", "Eliminar")]
        public async Task<IActionResult> Delete(string id)
        {
            if (string.IsNullOrEmpty(id) || !ObjectId.TryParse(id, out _))
            {
                return NotFound();
            }

            try
            {
                var aeropuertos = await _context.Aeropuertos
                    .Find(a => a._id == id)
                    .FirstOrDefaultAsync();

                if (aeropuertos == null)
                {
                    return NotFound();
                }

                return View(aeropuertos);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al cargar el aeropuerto {AeropuertoId} para eliminación.", id);
                TempData["Error"] = "No se pudo cargar el aeropuerto seleccionado.";
                return RedirectToAction(nameof(Index));
            }
        }

        // POST: Aeropuerto/Delete/5
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        [AutorizarPermiso("Aeropuertos", "Eliminar")]
        public async Task<IActionResult> DeleteConfirmed(string id)
        {
            if (string.IsNullOrEmpty(id) || !ObjectId.TryParse(id, out _))
            {
                return NotFound();
            }

            try
            {
                var tieneRutas = await _context.Rutas
                    .Find(r => r.origen.aeropuertoId == id || r.destino.aeropuertoId == id)
                    .AnyAsync();

                if (tieneRutas)
                {
                    var aeropuertos = await _context.Aeropuertos
                        .Find(a => a._id == id)
                        .FirstOrDefaultAsync();

                    if (aeropuertos == null)
                    {
                        return NotFound();
                    }

                    ModelState.AddModelError("", "No se puede eliminar el aeropuerto porque tiene rutas registradas.");
                    return View(aeropuertos);
                }

                var resultado = await _context.Aeropuertos
                    .DeleteOneAsync(a => a._id == id);

                if (resultado.DeletedCount == 0)
                {
                    return NotFound();
                }

                return RedirectToAction(nameof(Index));
            }
            catch (MongoWriteException ex)
            {
                _logger.LogError(ex, "Error de base de datos al eliminar el aeropuerto {AeropuertoId}.", id);
                TempData["Error"] = "No se pudo eliminar el aeropuerto. Verifique que no tenga registros asociados.";
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error inesperado al eliminar el aeropuerto {AeropuertoId}.", id);
                TempData["Error"] = "Ocurrió un error inesperado al eliminar el aeropuerto.";
            }

            return RedirectToAction(nameof(Index));
        }
    }
}
