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
    public class FrecuenciaController : Controller
    {
        private readonly AerolineaMongoContext _context;
        private readonly ILogger<FrecuenciaController> _logger;

        public FrecuenciaController(AerolineaMongoContext context, ILogger<FrecuenciaController> logger)
        {
            _context = context;
            _logger = logger;
        }

        // GET: Frecuencia
        [AutorizarPermiso("Frecuencias", "Ver")]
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
                _logger.LogError(ex, "Error al cargar el listado de frecuencias.");
                TempData["Error"] = "No se pudo cargar el listado de frecuencias.";
                return View(new List<Ruta>());
            }
        }

        // GET: Frecuencia/Details/5
        [AutorizarPermiso("Frecuencias", "Ver")]
        public async Task<IActionResult> Details(string id, int frecuencia)
        {
            if (string.IsNullOrEmpty(id) || !ObjectId.TryParse(id, out _))
            {
                return NotFound();
            }

            try
            {
                var ruta = await _context.Rutas
                    .Find(r => r._id == id)
                    .FirstOrDefaultAsync();

                if (ruta == null)
                {
                    return NotFound();
                }

                var frecuenciaRuta = ruta.frecuencias.FirstOrDefault(f => f.idSql == frecuencia);

                if (frecuenciaRuta == null)
                {
                    return NotFound();
                }

                ViewBag.Ruta = ruta;
                return View(frecuenciaRuta);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al obtener detalles de la frecuencia de la ruta {RutaId}.", id);
                TempData["Error"] = "No se pudieron cargar los detalles de la frecuencia.";
                return RedirectToAction(nameof(Index));
            }
        }

        // GET: Frecuencia/Create
        [AutorizarPermiso("Frecuencias", "Crear")]
        public async Task<IActionResult> Create()
        {
            try
            {
                await CargarListasAsync("", 0);
                return View();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al cargar el formulario de creación de frecuencia.");
                TempData["Error"] = "No se pudo cargar el formulario de creación de frecuencia.";
                return RedirectToAction(nameof(Index));
            }
        }

        // POST: Frecuencia/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        [AutorizarPermiso("Frecuencias", "Crear")]
        public async Task<IActionResult> Create(string? rutaId, [Bind("diaSemana,horaSalida,horaLlegada,activa")] FrecuenciaRuta frecuenciaRuta)
        {
            if (string.IsNullOrEmpty(rutaId) || !ObjectId.TryParse(rutaId, out _))
            {
                ModelState.AddModelError("rutaId", "Seleccione la ruta.");
            }

            if (!ModelState.IsValid)
            {
                await CargarListasAsync(rutaId, frecuenciaRuta.diaSemana);
                return View(frecuenciaRuta);
            }

            try
            {
                var ruta = await _context.Rutas
                    .Find(r => r._id == rutaId)
                    .FirstOrDefaultAsync();

                if (ruta == null)
                {
                    ModelState.AddModelError("rutaId", "Seleccione la ruta.");
                    await CargarListasAsync(rutaId, frecuenciaRuta.diaSemana);
                    return View(frecuenciaRuta);
                }

                ValidarFrecuencia(ruta, frecuenciaRuta, 0);

                if (!ModelState.IsValid)
                {
                    await CargarListasAsync(rutaId, frecuenciaRuta.diaSemana);
                    return View(frecuenciaRuta);
                }

                var rutas = await _context.Rutas
                    .Find(Builders<Ruta>.Filter.Empty)
                    .ToListAsync();

                var siguiente = 1;

                foreach (var otra in rutas)
                {
                    foreach (var frecuencia in otra.frecuencias)
                    {
                        if (frecuencia.idSql >= siguiente)
                        {
                            siguiente = frecuencia.idSql + 1;
                        }
                    }
                }

                frecuenciaRuta.idSql = siguiente;
                ruta.frecuencias.Add(frecuenciaRuta);
                ruta.frecuencias = ruta.frecuencias.OrderBy(f => f.diaSemana).ThenBy(f => f.horaSalida).ToList();

                await _context.Rutas.ReplaceOneAsync(r => r._id == rutaId, ruta);

                return RedirectToAction(nameof(Index));
            }
            catch (MongoWriteException ex)
            {
                _logger.LogError(ex, "Error de base de datos al crear la frecuencia.");
                ModelState.AddModelError("", "No se pudo guardar la frecuencia. Verifique los datos ingresados.");
                await CargarListasAsync(rutaId, frecuenciaRuta.diaSemana);
                return View(frecuenciaRuta);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error inesperado al crear la frecuencia.");
                ModelState.AddModelError("", "Ocurrió un error inesperado al guardar la frecuencia.");
                await CargarListasAsync(rutaId, frecuenciaRuta.diaSemana);
                return View(frecuenciaRuta);
            }
        }

        // GET: Frecuencia/Edit/5
        [AutorizarPermiso("Frecuencias", "Actualizar")]
        public async Task<IActionResult> Edit(string id, int frecuencia)
        {
            if (string.IsNullOrEmpty(id) || !ObjectId.TryParse(id, out _))
            {
                return NotFound();
            }

            try
            {
                var ruta = await _context.Rutas
                    .Find(r => r._id == id)
                    .FirstOrDefaultAsync();

                if (ruta == null)
                {
                    return NotFound();
                }

                var frecuenciaRuta = ruta.frecuencias.FirstOrDefault(f => f.idSql == frecuencia);

                if (frecuenciaRuta == null)
                {
                    return NotFound();
                }

                ViewBag.Ruta = ruta;
                await CargarListasAsync(id, frecuenciaRuta.diaSemana);
                return View(frecuenciaRuta);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al cargar la frecuencia de la ruta {RutaId} para edición.", id);
                TempData["Error"] = "No se pudo cargar la frecuencia seleccionada.";
                return RedirectToAction(nameof(Index));
            }
        }

        // POST: Frecuencia/Edit/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        [AutorizarPermiso("Frecuencias", "Actualizar")]
        public async Task<IActionResult> Edit(string id, int frecuencia, [Bind("idSql,diaSemana,horaSalida,horaLlegada,activa")] FrecuenciaRuta frecuenciaRuta)
        {
            if (string.IsNullOrEmpty(id) || !ObjectId.TryParse(id, out _))
            {
                return NotFound();
            }

            if (frecuencia != frecuenciaRuta.idSql)
            {
                return NotFound();
            }

            var ruta = await _context.Rutas
                .Find(r => r._id == id)
                .FirstOrDefaultAsync();

            if (ruta == null)
            {
                return NotFound();
            }

            var actual = ruta.frecuencias.FirstOrDefault(f => f.idSql == frecuencia);

            if (actual == null)
            {
                return NotFound();
            }

            ViewBag.Ruta = ruta;

            if (!ModelState.IsValid)
            {
                await CargarListasAsync(id, frecuenciaRuta.diaSemana);
                return View(frecuenciaRuta);
            }

            try
            {
                ValidarFrecuencia(ruta, frecuenciaRuta, frecuencia);

                if (!ModelState.IsValid)
                {
                    await CargarListasAsync(id, frecuenciaRuta.diaSemana);
                    return View(frecuenciaRuta);
                }

                actual.diaSemana = frecuenciaRuta.diaSemana;
                actual.horaSalida = frecuenciaRuta.horaSalida;
                actual.horaLlegada = frecuenciaRuta.horaLlegada;
                actual.activa = frecuenciaRuta.activa;
                ruta.frecuencias = ruta.frecuencias.OrderBy(f => f.diaSemana).ThenBy(f => f.horaSalida).ToList();

                var resultado = await _context.Rutas
                    .ReplaceOneAsync(r => r._id == id, ruta);

                if (resultado.MatchedCount == 0)
                {
                    return NotFound();
                }

                return RedirectToAction(nameof(Index));
            }
            catch (MongoWriteException ex)
            {
                _logger.LogError(ex, "Error de base de datos al actualizar la frecuencia de la ruta {RutaId}.", id);
                ModelState.AddModelError("", "No se pudo actualizar la frecuencia. Verifique los datos ingresados.");
                await CargarListasAsync(id, frecuenciaRuta.diaSemana);
                return View(frecuenciaRuta);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error inesperado al actualizar la frecuencia de la ruta {RutaId}.", id);
                ModelState.AddModelError("", "Ocurrió un error inesperado al actualizar la frecuencia.");
                await CargarListasAsync(id, frecuenciaRuta.diaSemana);
                return View(frecuenciaRuta);
            }
        }

        // GET: Frecuencia/Delete/5
        [AutorizarPermiso("Frecuencias", "Eliminar")]
        public async Task<IActionResult> Delete(string id, int frecuencia)
        {
            if (string.IsNullOrEmpty(id) || !ObjectId.TryParse(id, out _))
            {
                return NotFound();
            }

            try
            {
                var ruta = await _context.Rutas
                    .Find(r => r._id == id)
                    .FirstOrDefaultAsync();

                if (ruta == null)
                {
                    return NotFound();
                }

                var frecuenciaRuta = ruta.frecuencias.FirstOrDefault(f => f.idSql == frecuencia);

                if (frecuenciaRuta == null)
                {
                    return NotFound();
                }

                ViewBag.Ruta = ruta;
                return View(frecuenciaRuta);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al cargar la frecuencia de la ruta {RutaId} para eliminación.", id);
                TempData["Error"] = "No se pudo cargar la frecuencia seleccionada.";
                return RedirectToAction(nameof(Index));
            }
        }

        // POST: Frecuencia/Delete/5
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        [AutorizarPermiso("Frecuencias", "Eliminar")]
        public async Task<IActionResult> DeleteConfirmed(string id, int frecuencia)
        {
            if (string.IsNullOrEmpty(id) || !ObjectId.TryParse(id, out _))
            {
                return NotFound();
            }

            try
            {
                var ruta = await _context.Rutas
                    .Find(r => r._id == id)
                    .FirstOrDefaultAsync();

                if (ruta == null)
                {
                    return NotFound();
                }

                var frecuenciaRuta = ruta.frecuencias.FirstOrDefault(f => f.idSql == frecuencia);

                if (frecuenciaRuta == null)
                {
                    return NotFound();
                }

                var tieneVuelos = await _context.Vuelos
                    .Find(v => v.frecuencia.idSql == frecuencia)
                    .AnyAsync();

                if (tieneVuelos)
                {
                    ModelState.AddModelError("", "No se puede eliminar la frecuencia porque tiene vuelos programados. Puede desactivarla desde Editar.");
                    ViewBag.Ruta = ruta;
                    return View(frecuenciaRuta);
                }

                ruta.frecuencias.Remove(frecuenciaRuta);

                var resultado = await _context.Rutas
                    .ReplaceOneAsync(r => r._id == id, ruta);

                if (resultado.MatchedCount == 0)
                {
                    return NotFound();
                }

                return RedirectToAction(nameof(Index));
            }
            catch (MongoWriteException ex)
            {
                _logger.LogError(ex, "Error de base de datos al eliminar la frecuencia de la ruta {RutaId}.", id);
                TempData["Error"] = "No se pudo eliminar la frecuencia. Verifique que no tenga registros asociados.";
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error inesperado al eliminar la frecuencia de la ruta {RutaId}.", id);
                TempData["Error"] = "Ocurrió un error inesperado al eliminar la frecuencia.";
            }

            return RedirectToAction(nameof(Index));
        }

        private void ValidarFrecuencia(Ruta ruta, FrecuenciaRuta frecuencia, int idSqlActual)
        {
            if (frecuencia.horaSalida.Length == 5)
            {
                frecuencia.horaSalida += ":00";
            }

            if (frecuencia.horaLlegada.Length == 5)
            {
                frecuencia.horaLlegada += ":00";
            }

            if (TimeSpan.Parse(frecuencia.horaLlegada) <= TimeSpan.Parse(frecuencia.horaSalida))
            {
                ModelState.AddModelError("horaLlegada", "La hora de llegada debe ser posterior a la hora de salida.");
            }

            var horaSalida = frecuencia.horaSalida;

            if (ruta.frecuencias.Any(f => f.idSql != idSqlActual && f.diaSemana == frecuencia.diaSemana && f.horaSalida == horaSalida))
            {
                ModelState.AddModelError("horaSalida", "La ruta ya tiene una frecuencia ese día a esa hora.");
            }
        }

        private async Task CargarListasAsync(string? ruta, int dia)
        {
            var rutas = await _context.Rutas
                .Find(Builders<Ruta>.Filter.Empty)
                .SortBy(r => r.idSql)
                .ToListAsync();

            var listaRutas = new List<SelectListItem>();

            foreach (var item in rutas)
            {
                listaRutas.Add(new SelectListItem(item.RutaTexto + " · " + item.origen.localidad + " – " + item.destino.localidad, item._id, item._id == ruta));
            }

            var listaDias = new List<SelectListItem>();
            var dias = new[] { 1, 2, 3, 4, 5, 6, 7 };

            // 1 = lunes ... 7 = domingo
            foreach (var d in dias)
            {
                listaDias.Add(new SelectListItem(Vuelo.NombreDia(d), d.ToString(), d == dia));
            }

            ViewData["ruta"] = listaRutas;
            ViewData["diaSemana"] = listaDias;
        }
    }
}
