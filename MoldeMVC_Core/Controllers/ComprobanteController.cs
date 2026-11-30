using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using MongoDB.Driver;
using MoldeMVC_Core.Data;
using MoldeMVC_Core.Models;

namespace MoldeMVC_Core.Controllers
{
    [Authorize(Roles = "Superusuario,Administrador,Counter,Cliente")]
    public class ComprobanteController : Controller
    {
        private readonly AerolineaMongoContext _context;
        private readonly UserManager<IdentityUser> _userManager;

        public ComprobanteController(AerolineaMongoContext context, UserManager<IdentityUser> userManager)
        {
            _context = context;
            _userManager = userManager;
        }

        public async Task<IActionResult> Index(string? numero, bool imprimir)
        {
            var usuarioId = _userManager.GetUserId(User);
            var reservas = PuedeVerTodo()
                ? await _context.Reservas.Find(Builders<Reserva>.Filter.Empty).ToListAsync()
                : await _context.Reservas.Find(r => r.usuarioId == usuarioId).ToListAsync();

            var reservaIds = reservas.Select(r => r._id).ToList();

            var compras = await _context.Compras
                .Find(c => reservaIds.Contains(c.reservaId))
                .SortByDescending(c => c.fechaCompra)
                .ToListAsync();

            var compra = string.IsNullOrEmpty(numero)
                ? compras.FirstOrDefault(c => c.comprobantes.Any())
                : compras.FirstOrDefault(c => c.comprobantes.Any(x => x.numero == numero));

            if (!string.IsNullOrEmpty(numero) && compra == null)
            {
                ViewBag.Mensaje = "No se encontró el comprobante " + numero + " entre sus operaciones.";
            }

            ViewBag.Reservas = reservas.ToDictionary(r => r._id);
            ViewBag.Imprimir = imprimir && compra != null;

            if (compra != null)
            {
                var compraReservaId = compra.reservaId;
                var asignaciones = await _context.Asignaciones
                    .Find(a => a.reservaId == compraReservaId && (a.estado == "CONFIRMADA" || a.estado == "CANCELADA"))
                    .ToListAsync();

                var vueloIds = asignaciones.Select(a => a.vueloId).Distinct().ToList();
                var listaVuelos = await _context.Vuelos
                    .Find(v => vueloIds.Contains(v._id))
                    .ToListAsync();
                var vuelos = listaVuelos.ToDictionary(v => v._id);

                ViewBag.Compra = compra;
                ViewBag.Comprobante = string.IsNullOrEmpty(numero) ? compra.comprobantes.First() : compra.comprobantes.First(x => x.numero == numero);
                ViewBag.Asignaciones = asignaciones
                    .OrderBy(a => vuelos.ContainsKey(a.vueloId) ? vuelos[a.vueloId].Salida : DateTime.MaxValue)
                    .ThenBy(a => a.numeroAsiento)
                    .ToList();
                ViewBag.Vuelos = vuelos;
                ViewBag.Codigos = await CodigosPorVueloAsync(listaVuelos);
                ViewBag.Pasajeros = await DiccionarioPasajerosAsync(asignaciones.Select(a => a.pasajeroId).Distinct().ToList());
                ViewBag.Emisor = await _context.DatosEmisor
                    .Find(Builders<DatosEmisor>.Filter.Empty)
                    .FirstOrDefaultAsync();
            }

            return View(compras);
        }

        private async Task<Dictionary<string, string>> CodigosPorVueloAsync(List<Vuelo> vuelos)
        {
            var codigos = new Dictionary<string, string>();
            var aeronaves = await _context.Aeronaves
                .Find(Builders<Aeronave>.Filter.Empty)
                .ToListAsync();

            foreach (var vuelo in vuelos)
            {
                var aeronaveId = vuelo.aeronave == null ? "" : vuelo.aeronave.aeronaveId;
                var aeronave = aeronaves.FirstOrDefault(a => a._id == aeronaveId);

                if (aeronave != null)
                {
                    foreach (var asiento in aeronave.asientos)
                    {
                        codigos[vuelo._id + "-" + asiento.numeroAsiento] = asiento.codigo;
                    }
                }
            }

            return codigos;
        }

        private async Task<Dictionary<string, Pasajero>> DiccionarioPasajerosAsync(List<string> ids)
        {
            var pasajeros = await _context.Pasajeros
                .Find(p => ids.Contains(p._id))
                .ToListAsync();

            return pasajeros.ToDictionary(p => p._id);
        }

        private bool PuedeVerTodo()
        {
            return User.IsInRole("Superusuario") || User.IsInRole("Administrador") || User.IsInRole("Counter");
        }
    }
}
