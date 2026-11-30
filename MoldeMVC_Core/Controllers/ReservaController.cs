using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using MongoDB.Bson;
using MongoDB.Driver;
using MoldeMVC_Core.Data;
using MoldeMVC_Core.Models;
using Microsoft.AspNetCore.Authorization;
using MoldeMVC_Core.Filters;

namespace MoldeMVC_Core.Controllers
{
    [Authorize]
    public class ReservaController : Controller
    {
        private readonly AerolineaMongoContext _context;
        private readonly ILogger<ReservaController> _logger;
        private readonly UserManager<IdentityUser> _userManager;

        public ReservaController(AerolineaMongoContext context, UserManager<IdentityUser> userManager, ILogger<ReservaController> logger)
        {
            _context = context;
            _userManager = userManager;
            _logger = logger;
        }

        // GET: Reserva
        [AutorizarPermiso("Reservas", "Ver")]
        public async Task<IActionResult> Index()
        {
            try
            {
                await LiberarReservasVencidasAsync();

                var reservas = await _context.Reservas
                    .Find(Builders<Reserva>.Filter.Empty)
                    .SortByDescending(r => r.fechaCreacion)
                    .ToListAsync();

                ViewBag.Usuarios = await NombresUsuariosAsync();
                return View(reservas);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al cargar el listado de reservas.");
                TempData["Error"] = "No se pudo cargar el listado de reservas.";
                return View(new List<Reserva>());
            }
        }

        // GET: Reserva/Details/5
        [AutorizarPermiso("Reservas", "Ver")]
        public async Task<IActionResult> Details(string id)
        {
            if (string.IsNullOrEmpty(id) || !ObjectId.TryParse(id, out _))
            {
                return NotFound();
            }

            try
            {
                var reservas = await _context.Reservas
                    .Find(r => r._id == id)
                    .FirstOrDefaultAsync();

                if (reservas == null)
                {
                    return NotFound();
                }

                var asignaciones = await _context.Asignaciones
                    .Find(a => a.reservaId == id)
                    .ToListAsync();

                ViewBag.Usuarios = await NombresUsuariosAsync();
                ViewBag.Asignaciones = asignaciones;
                ViewBag.Vuelos = await DiccionarioVuelosAsync(asignaciones.Select(a => a.vueloId).Distinct().ToList());
                ViewBag.Pasajeros = await DiccionarioPasajerosAsync(asignaciones.Select(a => a.pasajeroId).Distinct().ToList());
                return View(reservas);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al obtener detalles de la reserva {ReservaId}.", id);
                TempData["Error"] = "No se pudieron cargar los detalles de la reserva.";
                return RedirectToAction(nameof(Index));
            }
        }

        // GET: Reserva/Create
        [AutorizarPermiso("Reservas", "Crear")]
        public async Task<IActionResult> Create()
        {
            try
            {
                await CargarListasAsync("", "PENDIENTE");
                return View();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al cargar el formulario de creación de reserva.");
                TempData["Error"] = "No se pudo cargar el formulario de creación de reserva.";
                return RedirectToAction(nameof(Index));
            }
        }

        // POST: Reserva/Create
        // To protect from overposting attacks, enable the specific properties you want to bind to.
        // For more details, see http://go.microsoft.com/fwlink/?LinkId=317598.
        [HttpPost]
        [ValidateAntiForgeryToken]
        [AutorizarPermiso("Reservas", "Crear")]
        public async Task<IActionResult> Create([Bind("usuarioId,fechaExpiracion,estado,motivoCancelacion")] Reserva reservas)
        {
            reservas._id = ObjectId.GenerateNewId().ToString();

            ModelState.Remove("_id");

            await ValidarReservaAsync(reservas, null);

            if (!ModelState.IsValid)
            {
                await CargarListasAsync(reservas.usuarioId, reservas.estado);
                return View(reservas);
            }

            try
            {
                var ultima = await _context.Reservas
                    .Find(Builders<Reserva>.Filter.Empty)
                    .SortByDescending(r => r.idSql)
                    .FirstOrDefaultAsync();

                reservas.idSql = ultima == null ? 1 : ultima.idSql + 1;
                reservas.codigoReserva = "RV" + reservas.idSql.ToString("D8");
                reservas.fechaCreacion = DateTime.Now;

                if (reservas.estado == "PENDIENTE" && reservas.fechaExpiracion == null)
                {
                    reservas.fechaExpiracion = DateTime.Now.AddMinutes(60);
                }

                await _context.Reservas.InsertOneAsync(reservas);

                return RedirectToAction(nameof(Index));
            }
            catch (MongoWriteException ex)
            {
                _logger.LogError(ex, "Error de base de datos al crear la reserva.");
                ModelState.AddModelError("", "No se pudo guardar la reserva. Verifique los datos ingresados.");
                await CargarListasAsync(reservas.usuarioId, reservas.estado);
                return View(reservas);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error inesperado al crear la reserva.");
                ModelState.AddModelError("", "Ocurrió un error inesperado al guardar la reserva.");
                await CargarListasAsync(reservas.usuarioId, reservas.estado);
                return View(reservas);
            }
        }

        // GET: Reserva/Edit/5
        [AutorizarPermiso("Reservas", "Actualizar")]
        public async Task<IActionResult> Edit(string id)
        {
            if (string.IsNullOrEmpty(id) || !ObjectId.TryParse(id, out _))
            {
                return NotFound();
            }

            try
            {
                var reservas = await _context.Reservas
                    .Find(r => r._id == id)
                    .FirstOrDefaultAsync();

                if (reservas == null)
                {
                    return NotFound();
                }

                await CargarListasAsync(reservas.usuarioId, reservas.estado);
                return View(reservas);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al cargar la reserva {ReservaId} para edición.", id);
                TempData["Error"] = "No se pudo cargar la reserva seleccionada.";
                return RedirectToAction(nameof(Index));
            }
        }

        // POST: Reserva/Edit/5
        // To protect from overposting attacks, enable the specific properties you want to bind to.
        // For more details, see http://go.microsoft.com/fwlink/?LinkId=317598.
        [HttpPost]
        [ValidateAntiForgeryToken]
        [AutorizarPermiso("Reservas", "Actualizar")]
        public async Task<IActionResult> Edit(string id, [Bind("_id,usuarioId,fechaExpiracion,estado,motivoCancelacion")] Reserva reservas)
        {
            if (string.IsNullOrEmpty(id) || !ObjectId.TryParse(id, out _))
            {
                return NotFound();
            }

            if (id != reservas._id)
            {
                return NotFound();
            }

            ModelState.Remove("_id");

            var original = await _context.Reservas
                .Find(r => r._id == id)
                .FirstOrDefaultAsync();

            if (original == null)
            {
                return NotFound();
            }

            reservas.idSql = original.idSql;
            reservas.codigoReserva = original.codigoReserva;
            reservas.fechaCreacion = original.fechaCreacion;

            await ValidarReservaAsync(reservas, original);

            if (!ModelState.IsValid)
            {
                await CargarListasAsync(reservas.usuarioId, reservas.estado);
                return View(reservas);
            }

            try
            {
                if (reservas.estado != "PENDIENTE")
                {
                    reservas.fechaExpiracion = null;
                }

                var resultado = await _context.Reservas
                    .ReplaceOneAsync(r => r._id == id, reservas);

                if (resultado.MatchedCount == 0)
                {
                    return NotFound();
                }

                if (original.estado != reservas.estado && (reservas.estado == "CANCELADA" || reservas.estado == "EXPIRADA"))
                {
                    var asignaciones = await _context.ObtenerAsignacionesQueOcupanAsync(
                        Builders<Asignacion>.Filter.Eq(a => a.reservaId, id));

                    foreach (var asignacion in asignaciones)
                    {
                        var asignacionId = asignacion._id;
                        asignacion.estado = reservas.estado == "CANCELADA" ? "CANCELADA" : "LIBERADA";
                        await _context.Asignaciones.ReplaceOneAsync(a => a._id == asignacionId, asignacion);
                    }
                }

                return RedirectToAction(nameof(Index));
            }
            catch (MongoWriteException ex)
            {
                _logger.LogError(ex, "Error de base de datos al actualizar la reserva {ReservaId}.", id);
                ModelState.AddModelError("", "No se pudo actualizar la reserva. Verifique los datos ingresados.");
                await CargarListasAsync(reservas.usuarioId, reservas.estado);
                return View(reservas);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error inesperado al actualizar la reserva {ReservaId}.", id);
                ModelState.AddModelError("", "Ocurrió un error inesperado al actualizar la reserva.");
                await CargarListasAsync(reservas.usuarioId, reservas.estado);
                return View(reservas);
            }
        }

        // GET: Reserva/Delete/5
        [AutorizarPermiso("Reservas", "Eliminar")]
        public async Task<IActionResult> Delete(string id)
        {
            if (string.IsNullOrEmpty(id) || !ObjectId.TryParse(id, out _))
            {
                return NotFound();
            }

            try
            {
                var reservas = await _context.Reservas
                    .Find(r => r._id == id)
                    .FirstOrDefaultAsync();

                if (reservas == null)
                {
                    return NotFound();
                }

                ViewBag.Usuarios = await NombresUsuariosAsync();
                return View(reservas);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al cargar la reserva {ReservaId} para eliminación.", id);
                TempData["Error"] = "No se pudo cargar la reserva seleccionada.";
                return RedirectToAction(nameof(Index));
            }
        }

        // POST: Reserva/Delete/5
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        [AutorizarPermiso("Reservas", "Eliminar")]
        public async Task<IActionResult> DeleteConfirmed(string id)
        {
            if (string.IsNullOrEmpty(id) || !ObjectId.TryParse(id, out _))
            {
                return NotFound();
            }

            try
            {
                var tieneAsignaciones = await _context.Asignaciones
                    .Find(a => a.reservaId == id)
                    .AnyAsync();

                var tieneCompras = await _context.Compras
                    .Find(c => c.reservaId == id)
                    .AnyAsync();

                if (tieneAsignaciones || tieneCompras)
                {
                    var reservas = await _context.Reservas
                        .Find(r => r._id == id)
                        .FirstOrDefaultAsync();

                    if (reservas == null)
                    {
                        return NotFound();
                    }

                    ModelState.AddModelError("", "No se puede eliminar la reserva porque tiene asientos asignados o una compra registrada.");
                    ViewBag.Usuarios = await NombresUsuariosAsync();
                    return View(reservas);
                }

                var resultado = await _context.Reservas
                    .DeleteOneAsync(r => r._id == id);

                if (resultado.DeletedCount == 0)
                {
                    return NotFound();
                }

                return RedirectToAction(nameof(Index));
            }
            catch (MongoWriteException ex)
            {
                _logger.LogError(ex, "Error de base de datos al eliminar la reserva {ReservaId}.", id);
                TempData["Error"] = "No se pudo eliminar la reserva. Verifique que no tenga registros asociados.";
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error inesperado al eliminar la reserva {ReservaId}.", id);
                TempData["Error"] = "Ocurrió un error inesperado al eliminar la reserva.";
            }

            return RedirectToAction(nameof(Index));
        }

        private async Task ValidarReservaAsync(Reserva reservas, Reserva? original)
        {
            if (!string.IsNullOrEmpty(reservas.usuarioId) && await _userManager.FindByIdAsync(reservas.usuarioId) == null)
            {
                ModelState.AddModelError("usuarioId", "Seleccione un usuario registrado.");
            }

            var estado = reservas.estado;
            var existeEstado = await _context.Catalogos
                .Find(c => c.tipo == "EstadoReserva" && c.codigo == estado)
                .AnyAsync();

            if (!existeEstado)
            {
                ModelState.AddModelError("estado", "Seleccione un estado válido.");
                return;
            }

            if (estado == "CANCELADA" && string.IsNullOrWhiteSpace(reservas.motivoCancelacion))
            {
                ModelState.AddModelError("motivoCancelacion", "Ingrese el motivo de la cancelación.");
            }

            if (original == null)
            {
                if (estado != "PENDIENTE")
                {
                    ModelState.AddModelError("estado", "Una reserva nueva se registra como PENDIENTE.");
                }

                return;
            }

            if ((original.estado == "CANCELADA" || original.estado == "EXPIRADA") && estado != original.estado)
            {
                ModelState.AddModelError("estado", "Una reserva cancelada o expirada no puede cambiar de estado.");
            }

            if (estado == "CONFIRMADA" && original.estado != "CONFIRMADA")
            {
                var reservaId = original._id;
                var pagada = await _context.Compras
                    .Find(c => c.reservaId == reservaId && c.estado == "PAGADA")
                    .AnyAsync();

                if (!pagada)
                {
                    ModelState.AddModelError("estado", "La reserva solo se confirma con una compra pagada.");
                }
            }
        }

        private async Task<Dictionary<string, string>> NombresUsuariosAsync()
        {
            var usuarios = await _userManager.Users.ToListAsync();
            var nombres = new Dictionary<string, string>();

            foreach (var usuario in usuarios)
            {
                nombres[usuario.Id] = usuario.UserName ?? usuario.Id;
            }

            return nombres;
        }

        private async Task CargarListasAsync(string usuario, string estado)
        {
            var usuarios = await _userManager.Users
                .OrderBy(u => u.UserName)
                .ToListAsync();

            var estados = await _context.Catalogos
                .Find(c => c.tipo == "EstadoReserva")
                .ToListAsync();

            ViewData["usuarioId"] = new SelectList(usuarios, "Id", "UserName", usuario);
            ViewData["estado"] = new SelectList(estados, "codigo", "descripcion", estado);
        }

        private async Task LiberarReservasVencidasAsync()
        {
            var pendientes = await _context.Reservas
                .Find(r => r.estado == "PENDIENTE")
                .ToListAsync();

            foreach (var reserva in pendientes.Where(r => r.Vencida))
            {
                var reservaId = reserva._id;
                reserva.estado = "EXPIRADA";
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

        private async Task<Dictionary<string, Vuelo>> DiccionarioVuelosAsync(List<string> ids)
        {
            var vuelos = await _context.Vuelos
                .Find(v => ids.Contains(v._id))
                .ToListAsync();

            return vuelos.ToDictionary(v => v._id);
        }

        private async Task<Dictionary<string, Pasajero>> DiccionarioPasajerosAsync(List<string> ids)
        {
            var pasajeros = await _context.Pasajeros
                .Find(p => ids.Contains(p._id))
                .ToListAsync();

            return pasajeros.ToDictionary(p => p._id);
        }
    }
}