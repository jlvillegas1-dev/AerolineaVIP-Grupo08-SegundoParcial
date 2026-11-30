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
    public class AeronaveController : Controller
    {
        private readonly AerolineaMongoContext _context;
        private readonly ILogger<AeronaveController> _logger;

        public AeronaveController(AerolineaMongoContext context, ILogger<AeronaveController> logger)
        {
            _context = context;
            _logger = logger;
        }

        // GET: Aeronave
        [AutorizarPermiso("Aeronaves", "Ver")]
        public async Task<IActionResult> Index()
        {
            try
            {
                var aeronaves = await _context.Aeronaves
                    .Find(Builders<Aeronave>.Filter.Empty)
                    .SortBy(a => a.matricula)
                    .ToListAsync();

                return View(aeronaves);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al cargar el listado de aeronaves.");
                TempData["Error"] = "No se pudo cargar el listado de aeronaves.";
                return View(new List<Aeronave>());
            }
        }

        // GET: Aeronave/Details/5
        [AutorizarPermiso("Aeronaves", "Ver")]
        public async Task<IActionResult> Details(string id)
        {
            if (string.IsNullOrEmpty(id) || !ObjectId.TryParse(id, out _))
            {
                return NotFound();
            }

            try
            {
                var aeronaves = await _context.Aeronaves
                    .Find(a => a._id == id)
                    .FirstOrDefaultAsync();

                if (aeronaves == null)
                {
                    return NotFound();
                }

                return View(aeronaves);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al obtener detalles de la aeronave {AeronaveId}.", id);
                TempData["Error"] = "No se pudieron cargar los detalles de la aeronave.";
                return RedirectToAction(nameof(Index));
            }
        }

        // GET: Aeronave/Create
        [AutorizarPermiso("Aeronaves", "Crear")]
        public async Task<IActionResult> Create()
        {
            try
            {
                await CargarListasAsync("DISPONIBLE", 0);
                return View();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al cargar el formulario de creación de aeronave.");
                TempData["Error"] = "No se pudo cargar el formulario de creación de aeronave.";
                return RedirectToAction(nameof(Index));
            }
        }

        // POST: Aeronave/Create
        // To protect from overposting attacks, enable the specific properties you want to bind to.
        // For more details, see http://go.microsoft.com/fwlink/?LinkId=317598.
        [HttpPost]
        [ValidateAntiForgeryToken]
        [AutorizarPermiso("Aeronaves", "Crear")]
        public async Task<IActionResult> Create([Bind("matricula,estado,modelo")] Aeronave aeronaves)
        {
            aeronaves._id = ObjectId.GenerateNewId().ToString();

            ModelState.Remove("_id");
            ModelState.Remove("modelo.fabricante");
            ModelState.Remove("modelo.nombre");
            ModelState.Remove("asientos");

            var modeloId = aeronaves.modelo == null ? 0 : aeronaves.modelo.idSql;

            if (!ModelState.IsValid)
            {
                await CargarListasAsync(aeronaves.estado, modeloId);
                return View(aeronaves);
            }

            try
            {
                aeronaves.matricula = aeronaves.matricula.Trim().ToUpper();
                var matricula = aeronaves.matricula;

                var existeMatricula = await _context.Aeronaves
                    .Find(a => a.matricula == matricula)
                    .AnyAsync();

                if (existeMatricula)
                {
                    ModelState.AddModelError("matricula", "Ya existe una aeronave registrada con esta matrícula.");
                    await CargarListasAsync(aeronaves.estado, modeloId);
                    return View(aeronaves);
                }

                var plantilla = await _context.Aeronaves
                    .Find(a => a.modelo.idSql == modeloId)
                    .FirstOrDefaultAsync();

                if (plantilla == null)
                {
                    ModelState.AddModelError("modelo.idSql", "Seleccione un modelo de aeronave válido.");
                    await CargarListasAsync(aeronaves.estado, modeloId);
                    return View(aeronaves);
                }

                var ultima = await _context.Aeronaves
                    .Find(Builders<Aeronave>.Filter.Empty)
                    .SortByDescending(a => a.idSql)
                    .FirstOrDefaultAsync();

                aeronaves.idSql = ultima == null ? 1 : ultima.idSql + 1;
                aeronaves.modelo = plantilla.modelo;
                aeronaves.asientos = plantilla.asientos;

                await _context.Aeronaves.InsertOneAsync(aeronaves);

                return RedirectToAction(nameof(Index));
            }
            catch (MongoWriteException ex)
            {
                _logger.LogError(ex, "Error de base de datos al crear la aeronave.");
                ModelState.AddModelError("", "No se pudo guardar la aeronave. Verifique los datos ingresados.");
                await CargarListasAsync(aeronaves.estado, modeloId);
                return View(aeronaves);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error inesperado al crear la aeronave.");
                ModelState.AddModelError("", "Ocurrió un error inesperado al guardar la aeronave.");
                await CargarListasAsync(aeronaves.estado, modeloId);
                return View(aeronaves);
            }
        }

        // GET: Aeronave/Edit/5
        [AutorizarPermiso("Aeronaves", "Actualizar")]
        public async Task<IActionResult> Edit(string id)
        {
            if (string.IsNullOrEmpty(id) || !ObjectId.TryParse(id, out _))
            {
                return NotFound();
            }

            try
            {
                var aeronaves = await _context.Aeronaves
                    .Find(a => a._id == id)
                    .FirstOrDefaultAsync();

                if (aeronaves == null)
                {
                    return NotFound();
                }

                await CargarListasAsync(aeronaves.estado, aeronaves.modelo.idSql);
                return View(aeronaves);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al cargar la aeronave {AeronaveId} para edición.", id);
                TempData["Error"] = "No se pudo cargar la aeronave seleccionada.";
                return RedirectToAction(nameof(Index));
            }
        }

        // POST: Aeronave/Edit/5
        // To protect from overposting attacks, enable the specific properties you want to bind to.
        // For more details, see http://go.microsoft.com/fwlink/?LinkId=317598.
        [HttpPost]
        [ValidateAntiForgeryToken]
        [AutorizarPermiso("Aeronaves", "Actualizar")]
        public async Task<IActionResult> Edit(string id, [Bind("_id,matricula,estado")] Aeronave aeronaves)
        {
            if (string.IsNullOrEmpty(id) || !ObjectId.TryParse(id, out _))
            {
                return NotFound();
            }

            if (id != aeronaves._id)
            {
                return NotFound();
            }

            ModelState.Remove("_id");
            ModelState.Remove("modelo");
            ModelState.Remove("asientos");

            var original = await _context.Aeronaves
                .Find(a => a._id == id)
                .FirstOrDefaultAsync();

            if (original == null)
            {
                return NotFound();
            }

            aeronaves.idSql = original.idSql;
            aeronaves.modelo = original.modelo;
            aeronaves.asientos = original.asientos;

            if (!ModelState.IsValid)
            {
                await CargarListasAsync(aeronaves.estado, aeronaves.modelo.idSql);
                return View(aeronaves);
            }

            try
            {
                aeronaves.matricula = aeronaves.matricula.Trim().ToUpper();
                var matricula = aeronaves.matricula;

                var matriculaUsadaPorOtro = await _context.Aeronaves
                    .Find(a => a.matricula == matricula && a._id != id)
                    .AnyAsync();

                if (matriculaUsadaPorOtro)
                {
                    ModelState.AddModelError("matricula", "Ya existe otra aeronave registrada con esta matrícula.");
                    await CargarListasAsync(aeronaves.estado, aeronaves.modelo.idSql);
                    return View(aeronaves);
                }

                var resultado = await _context.Aeronaves
                    .ReplaceOneAsync(a => a._id == id, aeronaves);

                if (resultado.MatchedCount == 0)
                {
                    return NotFound();
                }

                if (original.matricula != matricula)
                {
                    var vuelos = await _context.Vuelos
                        .Find(v => v.aeronave != null && v.aeronave.aeronaveId == id)
                        .ToListAsync();

                    foreach (var vuelo in vuelos)
                    {
                        var vueloId = vuelo._id;

                        if (vuelo.aeronave != null)
                        {
                            vuelo.aeronave.matricula = matricula;
                        }

                        await _context.Vuelos.ReplaceOneAsync(v => v._id == vueloId, vuelo);
                    }
                }

                return RedirectToAction(nameof(Index));
            }
            catch (MongoWriteException ex)
            {
                _logger.LogError(ex, "Error de base de datos al actualizar la aeronave {AeronaveId}.", id);
                ModelState.AddModelError("", "No se pudo actualizar la aeronave. Verifique los datos ingresados.");
                await CargarListasAsync(aeronaves.estado, aeronaves.modelo.idSql);
                return View(aeronaves);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error inesperado al actualizar la aeronave {AeronaveId}.", id);
                ModelState.AddModelError("", "Ocurrió un error inesperado al actualizar la aeronave.");
                await CargarListasAsync(aeronaves.estado, aeronaves.modelo.idSql);
                return View(aeronaves);
            }
        }

        // GET: Aeronave/Delete/5
        [AutorizarPermiso("Aeronaves", "Eliminar")]
        public async Task<IActionResult> Delete(string id)
        {
            if (string.IsNullOrEmpty(id) || !ObjectId.TryParse(id, out _))
            {
                return NotFound();
            }

            try
            {
                var aeronaves = await _context.Aeronaves
                    .Find(a => a._id == id)
                    .FirstOrDefaultAsync();

                if (aeronaves == null)
                {
                    return NotFound();
                }

                return View(aeronaves);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al cargar la aeronave {AeronaveId} para eliminación.", id);
                TempData["Error"] = "No se pudo cargar la aeronave seleccionada.";
                return RedirectToAction(nameof(Index));
            }
        }

        // POST: Aeronave/Delete/5
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        [AutorizarPermiso("Aeronaves", "Eliminar")]
        public async Task<IActionResult> DeleteConfirmed(string id)
        {
            if (string.IsNullOrEmpty(id) || !ObjectId.TryParse(id, out _))
            {
                return NotFound();
            }

            try
            {
                var tieneVuelos = await _context.Vuelos
                    .Find(v => v.aeronave != null && v.aeronave.aeronaveId == id)
                    .AnyAsync();

                if (tieneVuelos)
                {
                    var aeronaves = await _context.Aeronaves
                        .Find(a => a._id == id)
                        .FirstOrDefaultAsync();

                    if (aeronaves == null)
                    {
                        return NotFound();
                    }

                    ModelState.AddModelError("", "No se puede eliminar la aeronave porque tiene vuelos asignados.");
                    return View(aeronaves);
                }

                var resultado = await _context.Aeronaves
                    .DeleteOneAsync(a => a._id == id);

                if (resultado.DeletedCount == 0)
                {
                    return NotFound();
                }

                return RedirectToAction(nameof(Index));
            }
            catch (MongoWriteException ex)
            {
                _logger.LogError(ex, "Error de base de datos al eliminar la aeronave {AeronaveId}.", id);
                TempData["Error"] = "No se pudo eliminar la aeronave. Verifique que no tenga registros asociados.";
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error inesperado al eliminar la aeronave {AeronaveId}.", id);
                TempData["Error"] = "Ocurrió un error inesperado al eliminar la aeronave.";
            }

            return RedirectToAction(nameof(Index));
        }

        private async Task CargarListasAsync(string estado, int modelo)
        {
            var estados = await _context.Catalogos
                .Find(c => c.tipo == "EstadoAeronave")
                .ToListAsync();

            var aeronaves = await _context.Aeronaves
                .Find(Builders<Aeronave>.Filter.Empty)
                .ToListAsync();

            var modelos = new List<ModeloAeronave>();

            foreach (var aeronave in aeronaves)
            {
                if (!modelos.Any(m => m.idSql == aeronave.modelo.idSql))
                {
                    modelos.Add(aeronave.modelo);
                }
            }

            ViewData["estado"] = new SelectList(estados, "codigo", "descripcion", estado);
            ViewData["modelo"] = new SelectList(modelos, "idSql", "nombre", modelo);
        }
    }
}