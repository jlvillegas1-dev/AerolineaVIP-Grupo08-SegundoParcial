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
    public class PasajeroController : Controller
    {
        private readonly AerolineaMongoContext _context;
        private readonly ILogger<PasajeroController> _logger;

        public PasajeroController(AerolineaMongoContext context, ILogger<PasajeroController> logger)
        {
            _context = context;
            _logger = logger;
        }

        // GET: Pasajero
        [AutorizarPermiso("Pasajeros", "Ver")]
        public async Task<IActionResult> Index()
        {
            try
            {
                var pasajeros = await _context.Pasajeros
                    .Find(Builders<Pasajero>.Filter.Empty)
                    .SortBy(p => p.apellidos)
                    .ToListAsync();

                return View(pasajeros);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al cargar el listado de pasajeros.");
                TempData["Error"] = "No se pudo cargar el listado de pasajeros.";
                return View(new List<Pasajero>());
            }
        }

        // GET: Pasajero/Details/5
        [AutorizarPermiso("Pasajeros", "Ver")]
        public async Task<IActionResult> Details(string id)
        {
            if (string.IsNullOrEmpty(id) || !ObjectId.TryParse(id, out _))
            {
                return NotFound();
            }

            try
            {
                var pasajero = await _context.Pasajeros
                    .Find(p => p._id == id)
                    .FirstOrDefaultAsync();

                if (pasajero == null)
                {
                    return NotFound();
                }

                var asignaciones = await _context.Asignaciones
                    .Find(a => a.pasajeroId == id)
                    .ToListAsync();

                var idsVuelos = asignaciones.Select(a => a.vueloId).Distinct().ToList();
                var vuelos = await _context.Vuelos
                    .Find(Builders<Vuelo>.Filter.In(v => v._id, idsVuelos))
                    .ToListAsync();

                pasajero.CalcularViajes(asignaciones, vuelos);

                return View(pasajero);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al obtener detalles del pasajero {PasajeroId}.", id);
                TempData["Error"] = "No se pudieron cargar los detalles del pasajero.";
                return RedirectToAction(nameof(Index));
            }
        }

        // GET: Pasajero/Create
        [AutorizarPermiso("Pasajeros", "Crear")]
        public async Task<IActionResult> Create()
        {
            try
            {
                await CargarTiposAsync("CEDULA");
                return View();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al cargar el formulario de creación de pasajero.");
                TempData["Error"] = "No se pudo cargar el formulario de creación de pasajero.";
                return RedirectToAction(nameof(Index));
            }
        }

        // POST: Pasajero/Create
        // To protect from overposting attacks, enable the specific properties you want to bind to.
        // For more details, see http://go.microsoft.com/fwlink/?LinkId=317598.
        [HttpPost]
        [ValidateAntiForgeryToken]
        [AutorizarPermiso("Pasajeros", "Crear")]
        public async Task<IActionResult> Create([Bind("tipoDocumento,numeroDocumento,nombres,apellidos,fechaNacimiento,correo,telefono")] Pasajero pasajeros)
        {
            pasajeros._id = ObjectId.GenerateNewId().ToString();

            ModelState.Remove("_id");
            ModelState.Remove("tipoDocumento.descripcion");

            var tipo = pasajeros.tipoDocumento == null ? "" : pasajeros.tipoDocumento.codigo;

            await ValidarPasajeroAsync(pasajeros, null);

            if (!ModelState.IsValid)
            {
                await CargarTiposAsync(tipo);
                return View(pasajeros);
            }

            try
            {
                pasajeros.numeroDocumento = pasajeros.numeroDocumento.Trim().ToUpper();
                var numero = pasajeros.numeroDocumento;

                var existeDocumento = await _context.Pasajeros
                    .Find(p => p.tipoDocumento.codigo == tipo && p.numeroDocumento == numero)
                    .AnyAsync();

                if (existeDocumento)
                {
                    ModelState.AddModelError("numeroDocumento", "Ya existe un pasajero registrado con este documento.");
                    await CargarTiposAsync(tipo);
                    return View(pasajeros);
                }

                var ultimo = await _context.Pasajeros
                    .Find(Builders<Pasajero>.Filter.Empty)
                    .SortByDescending(p => p.idSql)
                    .FirstOrDefaultAsync();

                pasajeros.idSql = ultimo == null ? 1 : ultimo.idSql + 1;
                pasajeros.fechaRegistro = DateTime.Now;

                await _context.Pasajeros.InsertOneAsync(pasajeros);

                return RedirectToAction(nameof(Index));
            }
            catch (MongoWriteException ex)
            {
                _logger.LogError(ex, "Error de base de datos al crear el pasajero.");
                ModelState.AddModelError("", "No se pudo guardar el pasajero. Verifique los datos ingresados.");
                await CargarTiposAsync(tipo);
                return View(pasajeros);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error inesperado al crear el pasajero.");
                ModelState.AddModelError("", "Ocurrió un error inesperado al guardar el pasajero.");
                await CargarTiposAsync(tipo);
                return View(pasajeros);
            }
        }

        // GET: Pasajero/Edit/5
        [AutorizarPermiso("Pasajeros", "Actualizar")]
        public async Task<IActionResult> Edit(string id)
        {
            if (string.IsNullOrEmpty(id) || !ObjectId.TryParse(id, out _))
            {
                return NotFound();
            }

            try
            {
                var pasajeros = await _context.Pasajeros
                    .Find(p => p._id == id)
                    .FirstOrDefaultAsync();

                if (pasajeros == null)
                {
                    return NotFound();
                }

                await CargarTiposAsync(pasajeros.tipoDocumento.codigo);
                return View(pasajeros);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al cargar el pasajero {PasajeroId} para edición.", id);
                TempData["Error"] = "No se pudo cargar el pasajero seleccionado.";
                return RedirectToAction(nameof(Index));
            }
        }

        // POST: Pasajero/Edit/5
        // To protect from overposting attacks, enable the specific properties you want to bind to.
        // For more details, see http://go.microsoft.com/fwlink/?LinkId=317598.
        [HttpPost]
        [ValidateAntiForgeryToken]
        [AutorizarPermiso("Pasajeros", "Actualizar")]
        public async Task<IActionResult> Edit(string id, [Bind("_id,tipoDocumento,numeroDocumento,nombres,apellidos,fechaNacimiento,correo,telefono")] Pasajero pasajeros)
        {
            if (string.IsNullOrEmpty(id) || !ObjectId.TryParse(id, out _))
            {
                return NotFound();
            }

            if (id != pasajeros._id)
            {
                return NotFound();
            }

            ModelState.Remove("_id");
            ModelState.Remove("tipoDocumento.descripcion");

            var tipo = pasajeros.tipoDocumento == null ? "" : pasajeros.tipoDocumento.codigo;

            var original = await _context.Pasajeros
                .Find(p => p._id == id)
                .FirstOrDefaultAsync();

            if (original == null)
            {
                return NotFound();
            }

            pasajeros.idSql = original.idSql;
            pasajeros.fechaRegistro = original.fechaRegistro;

            await ValidarPasajeroAsync(pasajeros, original);

            if (!ModelState.IsValid)
            {
                await CargarTiposAsync(tipo);
                return View(pasajeros);
            }

            try
            {
                pasajeros.numeroDocumento = pasajeros.numeroDocumento.Trim().ToUpper();
                var numero = pasajeros.numeroDocumento;

                var documentoUsadoPorOtro = await _context.Pasajeros
                    .Find(p => p.tipoDocumento.codigo == tipo && p.numeroDocumento == numero && p._id != id)
                    .AnyAsync();

                if (documentoUsadoPorOtro)
                {
                    ModelState.AddModelError("numeroDocumento", "Ya existe otro pasajero registrado con este documento.");
                    await CargarTiposAsync(tipo);
                    return View(pasajeros);
                }

                var resultado = await _context.Pasajeros
                    .ReplaceOneAsync(p => p._id == id, pasajeros);

                if (resultado.MatchedCount == 0)
                {
                    return NotFound();
                }

                return RedirectToAction(nameof(Index));
            }
            catch (MongoWriteException ex)
            {
                _logger.LogError(ex, "Error de base de datos al actualizar el pasajero {PasajeroId}.", id);
                ModelState.AddModelError("", "No se pudo actualizar el pasajero. Verifique los datos ingresados.");
                await CargarTiposAsync(tipo);
                return View(pasajeros);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error inesperado al actualizar el pasajero {PasajeroId}.", id);
                ModelState.AddModelError("", "Ocurrió un error inesperado al actualizar el pasajero.");
                await CargarTiposAsync(tipo);
                return View(pasajeros);
            }
        }

        // GET: Pasajero/Delete/5
        [AutorizarPermiso("Pasajeros", "Eliminar")]
        public async Task<IActionResult> Delete(string id)
        {
            if (string.IsNullOrEmpty(id) || !ObjectId.TryParse(id, out _))
            {
                return NotFound();
            }

            try
            {
                var pasajeros = await _context.Pasajeros
                    .Find(p => p._id == id)
                    .FirstOrDefaultAsync();

                if (pasajeros == null)
                {
                    return NotFound();
                }

                return View(pasajeros);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al cargar el pasajero {PasajeroId} para eliminación.", id);
                TempData["Error"] = "No se pudo cargar el pasajero seleccionado.";
                return RedirectToAction(nameof(Index));
            }
        }

        // POST: Pasajero/Delete/5
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        [AutorizarPermiso("Pasajeros", "Eliminar")]
        public async Task<IActionResult> DeleteConfirmed(string id)
        {
            if (string.IsNullOrEmpty(id) || !ObjectId.TryParse(id, out _))
            {
                return NotFound();
            }

            try
            {
                var tieneReservas = await _context.Asignaciones
                    .Find(a => a.pasajeroId == id)
                    .AnyAsync();

                if (tieneReservas)
                {
                    var pasajeros = await _context.Pasajeros
                        .Find(p => p._id == id)
                        .FirstOrDefaultAsync();

                    if (pasajeros == null)
                    {
                        return NotFound();
                    }

                    ModelState.AddModelError("", "No se puede eliminar un pasajero que tiene reservas asociadas.");
                    return View(pasajeros);
                }

                var resultado = await _context.Pasajeros
                    .DeleteOneAsync(p => p._id == id);

                if (resultado.DeletedCount == 0)
                {
                    return NotFound();
                }

                return RedirectToAction(nameof(Index));
            }
            catch (MongoWriteException ex)
            {
                _logger.LogError(ex, "Error de base de datos al eliminar el pasajero {PasajeroId}.", id);
                TempData["Error"] = "No se pudo eliminar el pasajero. Verifique que no tenga registros asociados.";
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error inesperado al eliminar el pasajero {PasajeroId}.", id);
                TempData["Error"] = "Ocurrió un error inesperado al eliminar el pasajero.";
            }

            return RedirectToAction(nameof(Index));
        }

        private async Task ValidarPasajeroAsync(Pasajero pasajeros, Pasajero? original)
        {
            if (pasajeros.tipoDocumento == null || string.IsNullOrEmpty(pasajeros.tipoDocumento.codigo))
            {
                return;
            }

            var codigo = pasajeros.tipoDocumento.codigo;
            var tipo = await _context.Catalogos
                .Find(c => c.tipo == "TipoDocumentoIdentidad" && c.codigo == codigo)
                .FirstOrDefaultAsync();

            if (tipo == null)
            {
                ModelState.AddModelError("tipoDocumento.codigo", "Seleccione un tipo de documento válido.");
                return;
            }

            pasajeros.tipoDocumento.descripcion = tipo.descripcion;

            var cambioDocumento = original == null || original.numeroDocumento != pasajeros.numeroDocumento || original.tipoDocumento.codigo != codigo;

            if (codigo == "CEDULA" && cambioDocumento && !string.IsNullOrEmpty(pasajeros.numeroDocumento) && !pasajeros.CedulaValida(pasajeros.numeroDocumento))
            {
                ModelState.AddModelError("numeroDocumento", "Cédula inválida " + pasajeros.numeroDocumento);
            }

            if (pasajeros.fechaNacimiento != null && (pasajeros.fechaNacimiento.Value.Date > DateTime.Today || pasajeros.fechaNacimiento.Value.Year < 1900))
            {
                ModelState.AddModelError("fechaNacimiento", "La fecha debe ser posterior a 01/01/1900 y no puede ser futura.");
            }
        }

        private async Task CargarTiposAsync(string tipo)
        {
            var tipos = await _context.Catalogos
                .Find(c => c.tipo == "TipoDocumentoIdentidad")
                .ToListAsync();

            ViewData["tipoDocumento"] = new SelectList(tipos, "codigo", "descripcion", tipo);
        }
    }
}