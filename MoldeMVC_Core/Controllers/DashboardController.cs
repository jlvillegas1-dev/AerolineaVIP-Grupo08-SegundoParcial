using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MongoDB.Driver;
using MoldeMVC_Core.Data;
using MoldeMVC_Core.Models;

namespace MoldeMVC_Core.Controllers
{
    [Authorize(Roles = "Superusuario,Administrador")]
    public class DashboardController : Controller
    {
        private readonly AerolineaMongoContext _context;
        private readonly UserManager<IdentityUser> _userManager;
        private readonly ILogger<DashboardController> _logger;

        public DashboardController(AerolineaMongoContext context, UserManager<IdentityUser> userManager, ILogger<DashboardController> logger)
        {
            _context = context;
            _userManager = userManager;
            _logger = logger;
        }

        public async Task<IActionResult> Index()
        {
            try
            {
                await LiberarReservasVencidasAsync();

                var hoy = DateTime.Today;
                var semana = hoy.AddDays(7);

                var proximos = await _context.Vuelos
                    .Find(v => v.fechaOperacion >= hoy && v.fechaOperacion <= semana && v.estado != "CANCELADO")
                    .SortBy(v => v.fechaOperacion)
                    .ThenBy(v => v.frecuencia.horaSalida)
                    .ToListAsync();

                var asignacionesQueOcupan = await _context.ObtenerAsignacionesQueOcupanAsync(
                    Builders<Asignacion>.Filter.In(a => a.vueloId, proximos.Select(v => v._id)));
                Vuelo.CalcularOcupacion(proximos, asignacionesQueOcupan);

                var conAeronave = proximos.Where(v => v.aeronave != null).ToList();
                var capacidad = conAeronave.Sum(v => v.Capacidad ?? 0);
                var ocupados = conAeronave.Sum(v => v.AsientosOcupados);

                ViewBag.VuelosHoy = proximos.Count(v => v.fechaOperacion.Date == hoy);
                ViewBag.VuelosSemana = proximos.Count;
                ViewBag.VuelosSinAeronave = proximos.Count(v => v.aeronave == null);
                ViewBag.AsientosOcupados = ocupados;
                ViewBag.AsientosCapacidad = capacidad;
                ViewBag.Ocupacion = capacidad == 0 ? 0 : ocupados * 100.0 / capacidad;

                var reservas = await _context.Reservas
                    .Find(Builders<Reserva>.Filter.Empty)
                    .ToListAsync();

                ViewBag.ReservasPendientes = reservas.Count(r => r.estado == "PENDIENTE");
                ViewBag.ReservasConfirmadas = reservas.Count(r => r.estado == "CONFIRMADA");
                ViewBag.ReservasCanceladas = reservas.Count(r => r.estado == "CANCELADA");
                ViewBag.ReservasExpiradas = reservas.Count(r => r.estado == "EXPIRADA");
                ViewBag.ReservasHoy = reservas.Count(r => r.fechaCreacion.Date == hoy);

                var compras = await _context.Compras
                    .Find(Builders<Compra>.Filter.Empty)
                    .ToListAsync();

                var pagadas = compras.Where(c => c.EstaPagada).ToList();
                var inicioMes = new DateTime(hoy.Year, hoy.Month, 1);

                ViewBag.ComprasPagadas = pagadas.Count;
                ViewBag.IngresosTotales = pagadas.Sum(c => c.importe);
                ViewBag.IngresosMes = pagadas.Where(c => c.fechaCompra >= inicioMes).Sum(c => c.importe);
                ViewBag.PagosRechazados = compras.Sum(c => c.pagos.Count(p => p.estado == "RECHAZADO"));

                var idsProximos = proximos.Select(v => v._id).ToList();
                var asignacionesProximas = await _context.Asignaciones
                    .Find(a => idsProximos.Contains(a.vueloId) && a.estado == "CONFIRMADA")
                    .ToListAsync();

                ViewBag.CheckInCompletados = asignacionesProximas.Count(a => a.CheckInCompletado);
                ViewBag.CheckInPendientes = asignacionesProximas.Count(a => !a.CheckInCompletado);

                var aeronaves = await _context.Aeronaves
                    .Find(Builders<Aeronave>.Filter.Empty)
                    .ToListAsync();

                var pasajeros = await _context.Pasajeros
                    .Find(Builders<Pasajero>.Filter.Empty)
                    .ToListAsync();

                var usuarios = await _userManager.Users.ToListAsync();

                ViewBag.AeronavesDisponibles = aeronaves.Count(a => a.estado == "DISPONIBLE");
                ViewBag.AeronavesTotal = aeronaves.Count;
                ViewBag.Pasajeros = pasajeros.Count;
                ViewBag.Usuarios = usuarios.Count;
                ViewBag.Hora = DateTime.Now.ToString("dd/MM/yyyy HH:mm");

                return View(proximos.Take(8).ToList());
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al calcular los indicadores del panel.");
                TempData["Error"] = "No se pudieron calcular los indicadores del panel. Intente nuevamente.";
                ViewBag.Hora = DateTime.Now.ToString("dd/MM/yyyy HH:mm");
                return View(new List<Vuelo>());
            }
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
    }
}
