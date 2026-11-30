using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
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

        public async Task<IActionResult> Index(string? codigo, string? documento, string? mensaje)
        {
            ViewBag.Codigo = codigo;
            ViewBag.Documento = documento;

            if (string.IsNullOrEmpty(codigo) && string.IsNullOrEmpty(documento))
            {
                return View(new List<Asignacion>());
            }

            var reserva = await BuscarReservaAsync(codigo, documento);

            if (reserva == null)
            {
                return View(new List<Asignacion>());
            }

            var asignaciones = await CargarCheckInAsync(reserva, documento);

            if (mensaje == "registrado")
            {
                ViewBag.Exito = "Check-in completado para los pasajeros seleccionados.";
            }

            return View(asignaciones);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Registrar(string? codigo, string? documento, string[] seleccionados)
        {
            ViewBag.Codigo = codigo;
            ViewBag.Documento = documento;

            var reserva = await BuscarReservaAsync(codigo, documento);

            if (reserva == null)
            {
                return View("Index", new List<Asignacion>());
            }

            var asignaciones = await AsignacionesDeLaReservaAsync(reserva, documento);

            var vuelos = await DiccionarioVuelosAsync(asignaciones.Select(a => a.vueloId).Distinct().ToList());
            var elegidas = asignaciones.Where(a => seleccionados.Contains(a._id)).ToList();

            if (!elegidas.Any())
            {
                ModelState.AddModelError("", "Selecciona al menos un pasajero.");
            }

            if (elegidas.Any(a => !vuelos.ContainsKey(a.vueloId) || Elegibilidad(a, vuelos[a.vueloId]) != "elegible"))
            {
                ModelState.AddModelError("", "Uno de los pasajeros seleccionados no es elegible para el check-in en este momento.");
            }

            if (!ModelState.IsValid)
            {
                var lista = await CargarCheckInAsync(reserva, documento);
                return View("Index", lista);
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

            return RedirectToAction(nameof(Index), new { codigo = reserva.codigoReserva, documento, mensaje = "registrado" });
        }

        private async Task<Reserva?> BuscarReservaAsync(string? codigo, string? documento)
        {
            var codigoReserva = (codigo ?? "").Trim().ToUpper();
            var numeroDocumento = (documento ?? "").Trim().ToUpper();

            if (codigoReserva.Length != 10 || codigoReserva.Substring(0, 2) != "RV")
            {
                ModelState.AddModelError("codigo", "El código debe tener el formato RV seguido de 8 dígitos.");
            }

            if (numeroDocumento.Length < 5 || numeroDocumento.Length > 20)
            {
                ModelState.AddModelError("documento", "El documento debe tener entre 5 y 20 letras o números.");
            }

            if (!ModelState.IsValid)
            {
                return null;
            }

            var usuario = await _userManager.GetUserAsync(User);
            var cedulaPropia = usuario != null && usuario.PhoneNumber == numeroDocumento;

            if (User.IsInRole("Pasajero") && !cedulaPropia)
            {
                ModelState.AddModelError("documento", "Solo puedes hacer el check-in con tu propia cédula.");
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
                elegibilidad[asignacion._id] = vuelos.ContainsKey(asignacion.vueloId) ? Elegibilidad(asignacion, vuelos[asignacion.vueloId]) : "no_valido";
            }

            ViewBag.Reserva = reserva;
            ViewBag.Vuelos = vuelos;
            ViewBag.Codigos = await CodigosPorVueloAsync(listaVuelos);
            ViewBag.Pasajeros = await DiccionarioPasajerosAsync(asignaciones.Select(a => a.pasajeroId).Distinct().ToList());
            ViewBag.Elegibilidad = elegibilidad;

            return asignaciones
                .OrderBy(a => vuelos.ContainsKey(a.vueloId) ? vuelos[a.vueloId].Salida : DateTime.MaxValue)
                .ThenBy(a => a.numeroAsiento)
                .ToList();
        }

        private string Elegibilidad(Asignacion asignacion, Vuelo vuelo)
        {
            if (asignacion.checkIn != null && asignacion.checkIn.estado == "COMPLETADO")
            {
                return "completado";
            }

            if (asignacion.estado != "CONFIRMADA" || vuelo.estado == "CANCELADO")
            {
                return "no_valido";
            }

            var salida = vuelo.Salida;

            if (DateTime.Now < salida.AddHours(-48))
            {
                return "no_habilitado";
            }

            if (DateTime.Now >= salida)
            {
                return "cerrado";
            }

            return "elegible";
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
