using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using MongoDB.Bson;
using MongoDB.Driver;
using MoldeMVC_Core.Data;
using MoldeMVC_Core.Models;

namespace MoldeMVC_Core.Controllers
{
    [Authorize]
    public class CheckInController : Controller
    {
        private readonly AerolineaMongoContext _context;
        private readonly UserManager<IdentityUser> _userManager;

        public CheckInController(AerolineaMongoContext context, UserManager<IdentityUser> userManager)
        {
            _context = context;
            _userManager = userManager;
        }

        public async Task<IActionResult> Index([Bind("codigoReserva,numeroDocumento")] Asignacion busqueda, string? mensaje)
        {
            ViewBag.Asignaciones = new List<Asignacion>();

            if (string.IsNullOrEmpty(busqueda.codigoReserva) && string.IsNullOrEmpty(busqueda.numeroDocumento))
            {
                ModelState.Clear();
                return View(busqueda);
            }

            var reserva = await BuscarReservaAsync(busqueda);

            if (reserva == null)
            {
                return View(busqueda);
            }

            ViewBag.Asignaciones = await CargarCheckInAsync(reserva, busqueda.numeroDocumento);

            if (mensaje == "registrado")
            {
                ViewBag.Exito = "Check-in completado para los pasajeros seleccionados. Ya puedes ver el pase de abordar.";
            }

            return View(busqueda);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Registrar([Bind("codigoReserva,numeroDocumento,seleccionados")] Asignacion busqueda)
        {
            ViewBag.Asignaciones = new List<Asignacion>();

            var reserva = await BuscarReservaAsync(busqueda);

            if (reserva == null)
            {
                return View("Index", busqueda);
            }

            var asignaciones = await AsignacionesDeLaReservaAsync(reserva, busqueda.numeroDocumento);

            var vuelos = await DiccionarioVuelosAsync(asignaciones.Select(a => a.vueloId).Distinct().ToList());
            var elegidas = asignaciones.Where(a => busqueda.seleccionados.Contains(a._id)).ToList();

            if (!elegidas.Any())
            {
                ModelState.AddModelError("", "Selecciona al menos un pasajero.");
            }

            if (elegidas.Any(a => !vuelos.ContainsKey(a.vueloId) || a.Elegibilidad(vuelos[a.vueloId], DateTime.Now) != "elegible"))
            {
                ModelState.AddModelError("", "Uno de los pasajeros seleccionados no es elegible para el check-in en este momento.");
            }

            if (!ModelState.IsValid)
            {
                ViewBag.Asignaciones = await CargarCheckInAsync(reserva, busqueda.numeroDocumento);
                return View("Index", busqueda);
            }

            var todas = await _context.Asignaciones
                .Find(a => a.checkIn != null)
                .ToListAsync();

            var siguiente = 1;

            foreach (var otra in todas)
            {
                if (otra.checkIn != null && otra.checkIn.idSql >= siguiente)
                {
                    siguiente = otra.checkIn.idSql + 1;
                }
            }

            foreach (var asignacion in elegidas)
            {
                var asignacionId = asignacion._id;
                asignacion.checkIn = new CheckInAsignacion
                {
                    idSql = siguiente,
                    fechaRegistro = DateTime.Now,
                    estado = "COMPLETADO"
                };
                siguiente++;

                await _context.Asignaciones.ReplaceOneAsync(a => a._id == asignacionId, asignacion);
            }

            return RedirectToAction(nameof(Index), new { codigoReserva = reserva.codigoReserva, numeroDocumento = busqueda.numeroDocumento, mensaje = "registrado" });
        }

        public async Task<IActionResult> PaseAbordar(string id)
        {
            if (string.IsNullOrEmpty(id) || !ObjectId.TryParse(id, out _))
            {
                return NotFound();
            }

            var asignacion = await _context.Asignaciones
                .Find(a => a._id == id)
                .FirstOrDefaultAsync();

            if (asignacion == null || !asignacion.CheckInCompletado)
            {
                return NotFound();
            }

            var reservaId = asignacion.reservaId;
            var pasajeroId = asignacion.pasajeroId;
            var vueloId = asignacion.vueloId;

            var reserva = await _context.Reservas
                .Find(r => r._id == reservaId)
                .FirstOrDefaultAsync();

            var pasajero = await _context.Pasajeros
                .Find(p => p._id == pasajeroId)
                .FirstOrDefaultAsync();

            var vuelo = await _context.Vuelos
                .Find(v => v._id == vueloId)
                .FirstOrDefaultAsync();

            if (reserva == null || pasajero == null || vuelo == null)
            {
                return NotFound();
            }

            var usuario = await _userManager.GetUserAsync(User);
            var cedulaPropia = usuario != null && usuario.PhoneNumber == pasajero.numeroDocumento;

            if (reserva.usuarioId != _userManager.GetUserId(User) && !PuedeVerTodo() && !cedulaPropia)
            {
                return Forbid();
            }

            var codigos = await CodigosPorVueloAsync(new List<Vuelo> { vuelo });

            asignacion.VueloAsignado = vuelo;
            ViewBag.Reserva = reserva;
            ViewBag.Pasajero = pasajero;
            ViewBag.Asiento = Asignacion.CodigoAsiento(codigos, vueloId, asignacion.numeroAsiento);
            ViewBag.Emisor = await _context.DatosEmisor
                .Find(Builders<DatosEmisor>.Filter.Empty)
                .FirstOrDefaultAsync();

            return View(asignacion);
        }

        private async Task<Reserva?> BuscarReservaAsync(Asignacion busqueda)
        {
            if (!ModelState.IsValid)
            {
                return null;
            }

            var codigoReserva = (busqueda.codigoReserva ?? "").Trim().ToUpper();
            var numeroDocumento = (busqueda.numeroDocumento ?? "").Trim().ToUpper();

            var usuario = await _userManager.GetUserAsync(User);
            var cedulaPropia = usuario != null && usuario.PhoneNumber == numeroDocumento;

            if (User.IsInRole("Pasajero") && !cedulaPropia)
            {
                ModelState.AddModelError("numeroDocumento", "Solo puedes hacer el check-in con tu propia cédula.");
                return null;
            }

            var reserva = await _context.Reservas
                .Find(r => r.codigoReserva == codigoReserva)
                .FirstOrDefaultAsync();

            if (reserva == null || (reserva.usuarioId != _userManager.GetUserId(User) && !PuedeVerTodo() && !cedulaPropia))
            {
                ModelState.AddModelError("", "No se encontró una reserva con esos datos.");
                return null;
            }

            var pasajeros = await _context.Pasajeros
                .Find(p => p.numeroDocumento == numeroDocumento)
                .ToListAsync();

            var reservaId = reserva._id;
            var pasajeroIds = pasajeros.Select(p => p._id).ToList();

            var pertenece = pasajeroIds.Any() && await _context.Asignaciones
                .Find(a => a.reservaId == reservaId && pasajeroIds.Contains(a.pasajeroId))
                .AnyAsync();

            if (!pertenece)
            {
                ModelState.AddModelError("", "No se encontró una reserva con esos datos.");
                return null;
            }

            if (reserva.estado != "CONFIRMADA")
            {
                ModelState.AddModelError("", "El check-in solo puede completarse para reservas pagadas.");
                return null;
            }

            return reserva;
        }

        private async Task<List<Asignacion>> AsignacionesDeLaReservaAsync(Reserva reserva, string? documento)
        {
            var reservaId = reserva._id;
            var asignaciones = await _context.Asignaciones
                .Find(a => a.reservaId == reservaId)
                .ToListAsync();

            if (User.IsInRole("Pasajero") || (reserva.usuarioId != _userManager.GetUserId(User) && !PuedeVerTodo()))
            {
                var numeroDocumento = (documento ?? "").Trim().ToUpper();
                var pasajeros = await _context.Pasajeros
                    .Find(p => p.numeroDocumento == numeroDocumento)
                    .ToListAsync();
                var pasajeroIds = pasajeros.Select(p => p._id).ToList();

                asignaciones = asignaciones.Where(a => pasajeroIds.Contains(a.pasajeroId)).ToList();
            }

            return asignaciones;
        }

        private async Task<List<Asignacion>> CargarCheckInAsync(Reserva reserva, string? documento)
        {
            var asignaciones = await AsignacionesDeLaReservaAsync(reserva, documento);

            var vueloIds = asignaciones.Select(a => a.vueloId).Distinct().ToList();
            var listaVuelos = await _context.Vuelos
                .Find(v => vueloIds.Contains(v._id))
                .ToListAsync();
            var vuelos = listaVuelos.ToDictionary(v => v._id);
            var elegibilidad = new Dictionary<string, string>();

            foreach (var asignacion in asignaciones)
            {
                elegibilidad[asignacion._id] = vuelos.ContainsKey(asignacion.vueloId) ? asignacion.Elegibilidad(vuelos[asignacion.vueloId], DateTime.Now) : "no_valido";
            }

            ViewBag.Reserva = reserva;
            ViewBag.Vuelos = vuelos;
            ViewBag.Codigos = await CodigosPorVueloAsync(listaVuelos);
            ViewBag.Pasajeros = await DiccionarioPasajerosAsync(asignaciones.Select(a => a.pasajeroId).Distinct().ToList());
            ViewBag.Elegibilidad = elegibilidad;
            ViewBag.Completados = asignaciones.Count(a => a.CheckInCompletado);
            ViewBag.HayElegibles = elegibilidad.ContainsValue("elegible");

            return asignaciones
                .OrderBy(a => vuelos.ContainsKey(a.vueloId) ? vuelos[a.vueloId].Salida : DateTime.MaxValue)
                .ThenBy(a => a.numeroAsiento)
                .ToList();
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

        private bool PuedeVerTodo()
        {
            return User.IsInRole("Superusuario") || User.IsInRole("Administrador") || User.IsInRole("Counter");
        }
    }
}
