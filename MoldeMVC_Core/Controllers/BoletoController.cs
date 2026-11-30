using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using MongoDB.Driver;
using MoldeMVC_Core.Data;
using MoldeMVC_Core.Models;

namespace MoldeMVC_Core.Controllers
{
    [Authorize(Roles = "Cliente,Pasajero")]
    public class BoletoController : Controller
    {
        private readonly AerolineaMongoContext _context;
        private readonly UserManager<IdentityUser> _userManager;
        private readonly ILogger<BoletoController> _logger;

        public BoletoController(AerolineaMongoContext context, UserManager<IdentityUser> userManager, ILogger<BoletoController> logger)
        {
            _context = context;
            _userManager = userManager;
            _logger = logger;
        }

        public async Task<IActionResult> Index()
        {
            try
            {
                var usuario = await _userManager.GetUserAsync(User);
                var cedula = usuario == null || usuario.PhoneNumber == null ? "" : usuario.PhoneNumber;
                ViewBag.Cedula = cedula;

                var pasajeros = await _context.Pasajeros
                    .Find(p => p.numeroDocumento == cedula)
                    .ToListAsync();
                var pasajeroIds = pasajeros.Select(p => p._id).ToList();

                var asignaciones = await _context.Asignaciones
                    .Find(a => pasajeroIds.Contains(a.pasajeroId) && a.estado == "CONFIRMADA")
                    .ToListAsync();

                var vueloIds = asignaciones.Select(a => a.vueloId).Distinct().ToList();
                var listaVuelos = await _context.Vuelos
                    .Find(v => vueloIds.Contains(v._id))
                    .ToListAsync();
                var vuelos = listaVuelos.ToDictionary(v => v._id);

                var reservaIds = asignaciones.Select(a => a.reservaId).Distinct().ToList();
                var listaReservas = await _context.Reservas
                    .Find(r => reservaIds.Contains(r._id))
                    .ToListAsync();
                var reservas = listaReservas.ToDictionary(r => r._id);

                var aeronaves = await _context.Aeronaves
                    .Find(Builders<Aeronave>.Filter.Empty)
                    .ToListAsync();

                var asientos = new Dictionary<string, string>();
                foreach (var asignacion in asignaciones)
                {
                    asientos[asignacion._id] = asignacion.numeroAsiento.ToString();

                    if (vuelos.ContainsKey(asignacion.vueloId) && vuelos[asignacion.vueloId].aeronave != null)
                    {
                        var aeronaveId = vuelos[asignacion.vueloId].aeronave.aeronaveId;
                        var aeronave = aeronaves.FirstOrDefault(a => a._id == aeronaveId);
                        if (aeronave != null)
                        {
                            var asiento = aeronave.asientos.FirstOrDefault(s => s.numeroAsiento == asignacion.numeroAsiento);
                            if (asiento != null)
                            {
                                asientos[asignacion._id] = asiento.codigo;
                            }
                        }
                    }
                }

                ViewBag.Vuelos = vuelos;
                ViewBag.Reservas = reservas;
                ViewBag.Asientos = asientos;
                ViewBag.Pasajeros = pasajeros.ToDictionary(p => p._id);

                var boletos = asignaciones
                    .Where(a => vuelos.ContainsKey(a.vueloId))
                    .OrderBy(a => vuelos[a.vueloId].Salida)
                    .ToList();

                return View(boletos);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al cargar los boletos del pasajero.");
                TempData["Error"] = "No se pudieron cargar tus boletos. Intente nuevamente.";
                return View(new List<Asignacion>());
            }
        }
    }
}
