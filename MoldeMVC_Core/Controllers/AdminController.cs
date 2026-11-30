using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MongoDB.Bson;
using MongoDB.Driver;
using MoldeMVC_Core.Data;
using MoldeMVC_Core.Models;
using System.Globalization;

namespace MoldeMVC_Core.Controllers
{
    [Authorize(Roles = "Superusuario,Administrador,Counter")]
    public class AdminController : Controller
    {
        private readonly AerolineaMongoContext _context;
        private readonly UserManager<IdentityUser> _userManager;

        public AdminController(AerolineaMongoContext context, UserManager<IdentityUser> userManager)
        {
            _context = context;
            _userManager = userManager;
        }

        [Authorize(Roles = "Superusuario,Administrador")]
        public async Task<IActionResult> Vuelos(DateTime? desde, DateTime? hasta, string? ruta, string? estado, string? mensaje)
        {
            var fechaDesde = DateTime.Today.AddDays(-30);
            var fechaHasta = DateTime.Today.AddDays(30);

            if (desde != null)
            {
                fechaDesde = desde.Value.Date;
            }

            if (hasta != null)
            {
                fechaHasta = hasta.Value.Date;
            }

            if (fechaHasta < fechaDesde)
            {
                ViewBag.Error = "La fecha hasta no puede ser anterior a la fecha desde.";
                fechaHasta = fechaDesde;
            }
            else if ((fechaHasta - fechaDesde).TotalDays > 366)
            {
                ViewBag.Error = "El rango no puede superar 366 días.";
                fechaHasta = fechaDesde.AddDays(366);
            }

            await LiberarReservasVencidasAsync();

            var inicio = fechaDesde.Date;
            var fin = fechaHasta.Date;
            var vuelos = await _context.Vuelos
                .Find(v => v.fechaOperacion >= inicio && v.fechaOperacion <= fin)
                .SortBy(v => v.fechaOperacion)
                .ThenBy(v => v.frecuencia.horaSalida)
                .ToListAsync();

            if (!string.IsNullOrEmpty(ruta))
            {
                vuelos = vuelos.Where(v => v.ruta.origen.codigoIATA + "-" + v.ruta.destino.codigoIATA == ruta).ToList();
            }

            if (!string.IsNullOrEmpty(estado))
            {
                vuelos = vuelos.Where(v => v.estado == estado).ToList();
            }

            var asignaciones = await _context.ObtenerAsignacionesQueOcupanAsync(
                Builders<Asignacion>.Filter.In(a => a.vueloId, vuelos.Select(v => v._id)));
            Vuelo.CalcularOcupacion(vuelos, asignaciones);

            var rutas = await _context.Rutas
                .Find(Builders<Ruta>.Filter.Empty)
                .SortBy(r => r.idSql)
                .ToListAsync();

            var itinerarios = await _context.Itinerarios
                .Find(Builders<Itinerario>.Filter.Empty)
                .SortByDescending(i => i.referencia)
                .ToListAsync();

            var idsTramos = new List<string>();

            foreach (var itinerario in itinerarios)
            {
                foreach (var tramo in itinerario.tramos)
                {
                    if (!idsTramos.Contains(tramo.vueloId))
                    {
                        idsTramos.Add(tramo.vueloId);
                    }
                }
            }

            var vuelosTramos = await DiccionarioVuelosAsync(idsTramos);

            itinerarios = itinerarios
                .Where(i => i.tramos.Any(t => vuelosTramos.ContainsKey(t.vueloId) && vuelosTramos[t.vueloId].fechaOperacion >= inicio && vuelosTramos[t.vueloId].fechaOperacion <= fin))
                .ToList();

            ViewBag.Desde = fechaDesde.ToString("yyyy-MM-dd");
            ViewBag.Hasta = fechaHasta.ToString("yyyy-MM-dd");
            ViewBag.Ruta = rutas.Any(r => r.origen.codigoIATA + "-" + r.destino.codigoIATA == ruta) ? ruta : "";
            ViewBag.Estado = estado == "PROGRAMADO" || estado == "CONFIRMADO" || estado == "CANCELADO" || estado == "COMPLETADO" ? estado : "";
            ViewBag.Mensaje = mensaje;
            ViewBag.Rutas = rutas;
            ViewBag.Itinerarios = itinerarios;
            ViewBag.VuelosTramos = vuelosTramos;
            return View(vuelos);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Superusuario,Administrador")]
        public async Task<IActionResult> GenerarVuelos(DateTime? desde, DateTime? hasta)
        {
            if (desde == null || hasta == null)
            {
                return RedirectToAction(nameof(Vuelos), new { mensaje = "Ingrese las fechas desde y hasta para generar vuelos." });
            }

            var fechaDesde = desde.Value.Date;
            var fechaHasta = hasta.Value.Date;

            if (fechaDesde < DateTime.Today.AddDays(7))
            {
                return RedirectToAction(nameof(Vuelos), new { desde = fechaDesde.ToString("yyyy-MM-dd"), hasta = fechaHasta.ToString("yyyy-MM-dd"), mensaje = "Para generar vuelos la fecha desde debe ser desde el " + DateTime.Today.AddDays(7).ToString("dd/MM/yyyy") + " (7 días de anticipación)." });
            }

            if (fechaHasta < fechaDesde || (fechaHasta - fechaDesde).TotalDays > 92)
            {
                return RedirectToAction(nameof(Vuelos), new { desde = fechaDesde.ToString("yyyy-MM-dd"), hasta = fechaHasta.ToString("yyyy-MM-dd"), mensaje = "El rango para generar vuelos no puede superar 92 días." });
            }

            var rutas = await _context.Rutas
                .Find(r => r.activa)
                .ToListAsync();

            var aeronaves = await _context.Aeronaves
                .Find(Builders<Aeronave>.Filter.Empty)
                .SortBy(a => a.matricula)
                .ToListAsync();

            var ultimoVuelo = await _context.Vuelos
                .Find(Builders<Vuelo>.Filter.Empty)
                .SortByDescending(v => v.idSql)
                .FirstOrDefaultAsync();

            var siguienteVuelo = ultimoVuelo == null ? 1 : ultimoVuelo.idSql + 1;
            var aeronavePorFrecuencia = new Dictionary<int, string>();
            var creados = 0;
            var itinerariosCreados = 0;

            for (var fecha = fechaDesde; fecha <= fechaHasta; fecha = fecha.AddDays(1))
            {
                var dia = Vuelo.DiaSemana(fecha);
                var fechaVuelo = fecha;

                foreach (var ruta in rutas)
                {
                    foreach (var frecuencia in ruta.frecuencias.Where(f => f.activa && f.diaSemana == dia))
                    {
                        var frecuenciaId = frecuencia.idSql;

                        var existe = await _context.Vuelos
                            .Find(v => v.frecuencia.idSql == frecuenciaId && v.fechaOperacion == fechaVuelo)
                            .AnyAsync();

                        if (!existe)
                        {
                            if (!aeronavePorFrecuencia.ContainsKey(frecuenciaId))
                            {
                                var anterior = await _context.Vuelos
                                    .Find(v => v.frecuencia.idSql == frecuenciaId && v.aeronave != null)
                                    .SortByDescending(v => v.fechaOperacion)
                                    .FirstOrDefaultAsync();

                                aeronavePorFrecuencia[frecuenciaId] = anterior == null || anterior.aeronave == null ? "" : anterior.aeronave.aeronaveId;
                            }

                            var candidatas = aeronaves
                                .Where(a => a.estado == "DISPONIBLE")
                                .OrderBy(a => a._id == aeronavePorFrecuencia[frecuenciaId] ? 0 : 1)
                                .ToList();

                            Aeronave? elegida = null;

                            foreach (var aeronave in candidatas)
                            {
                                if (elegida == null && !await AeronaveConConflictoAsync(aeronave._id, fechaVuelo, frecuencia.horaSalida, frecuencia.horaLlegada, ""))
                                {
                                    elegida = aeronave;
                                }
                            }

                            var vuelos = new Vuelo
                            {
                                _id = ObjectId.GenerateNewId().ToString(),
                                idSql = siguienteVuelo,
                                fechaOperacion = fechaVuelo,
                                estado = "PROGRAMADO",
                                ruta = new RutaVuelo
                                {
                                    rutaId = ruta._id,
                                    tarifaReferencial = ruta.tarifaReferencial,
                                    origen = ruta.origen,
                                    destino = ruta.destino
                                },
                                frecuencia = new FrecuenciaVuelo
                                {
                                    idSql = frecuencia.idSql,
                                    diaSemana = frecuencia.diaSemana,
                                    horaSalida = frecuencia.horaSalida,
                                    horaLlegada = frecuencia.horaLlegada
                                },
                                aeronave = elegida == null ? null : new AeronaveVuelo
                                {
                                    aeronaveId = elegida._id,
                                    matricula = elegida.matricula,
                                    modelo = elegida.modelo.nombre,
                                    fabricante = elegida.modelo.fabricante,
                                    capacidadAsientos = elegida.modelo.capacidadAsientos
                                }
                            };

                            await _context.Vuelos.InsertOneAsync(vuelos);
                            siguienteVuelo++;
                            creados++;
                        }
                    }
                }

                if (await GenerarItinerarioAsync(fechaVuelo))
                {
                    itinerariosCreados++;
                }
            }

            return RedirectToAction(nameof(Vuelos), new
            {
                desde = fechaDesde.ToString("yyyy-MM-dd"),
                hasta = fechaHasta.ToString("yyyy-MM-dd"),
                mensaje = "Se generaron " + creados + " vuelos y " + itinerariosCreados + " itinerarios según las frecuencias aprobadas."
            });
        }

        [Authorize(Roles = "Superusuario,Administrador")]
        public async Task<IActionResult> Aeronaves(string? id, string? vista, string? mensaje)
        {
            var aeronaves = await _context.Aeronaves
                .Find(Builders<Aeronave>.Filter.Empty)
                .SortBy(a => a.matricula)
                .ToListAsync();

            var hoy = DateTime.Today;
            var proximos = await _context.Vuelos
                .Find(v => v.fechaOperacion >= hoy && v.aeronave != null && v.estado != "CANCELADO" && v.estado != "COMPLETADO")
                .SortBy(v => v.fechaOperacion)
                .ThenBy(v => v.frecuencia.horaSalida)
                .ToListAsync();

            var seleccionada = aeronaves.FirstOrDefault(a => a._id == id);
            var estados = await _context.Catalogos
                .Find(c => c.tipo == "EstadoAeronave")
                .ToListAsync();

            ViewBag.Proximos = proximos;
            ViewBag.Seleccionada = seleccionada;
            ViewBag.Vista = vista == "estado" || vista == "asignaciones" ? vista : "consultar";
            ViewBag.Estados = estados;
            ViewBag.Mensaje = mensaje;
            return View(aeronaves);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Superusuario,Administrador")]
        public async Task<IActionResult> ActualizarAeronave(string id, string? matricula, string? estado)
        {
            if (string.IsNullOrEmpty(id) || !ObjectId.TryParse(id, out _))
            {
                return NotFound();
            }

            var aeronave = await _context.Aeronaves
                .Find(a => a._id == id)
                .FirstOrDefaultAsync();

            if (aeronave == null)
            {
                return NotFound();
            }

            var nuevaMatricula = (matricula ?? "").Trim().ToUpper();
            var permitidos = "ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789-";
            var matriculaValida = nuevaMatricula.Length > 0 && nuevaMatricula.Length <= 15;

            foreach (var caracter in nuevaMatricula)
            {
                if (!permitidos.Contains(caracter))
                {
                    matriculaValida = false;
                }
            }

            if (!matriculaValida)
            {
                return RedirectToAction(nameof(Aeronaves), new { id, vista = "estado", mensaje = "La matrícula es obligatoria, de máximo 15 caracteres, con letras, números y guiones." });
            }

            var repetida = await _context.Aeronaves
                .Find(a => a.matricula == nuevaMatricula && a._id != id)
                .AnyAsync();

            if (repetida)
            {
                return RedirectToAction(nameof(Aeronaves), new { id, vista = "estado", mensaje = "La matrícula " + nuevaMatricula + " ya está registrada." });
            }

            var existeEstado = await _context.Catalogos
                .Find(c => c.tipo == "EstadoAeronave" && c.codigo == estado)
                .AnyAsync();

            if (!existeEstado || estado == null)
            {
                return RedirectToAction(nameof(Aeronaves), new { id, vista = "estado", mensaje = "Seleccione un estado operativo válido." });
            }

            var cambioMatricula = aeronave.matricula != nuevaMatricula;
            aeronave.matricula = nuevaMatricula;
            aeronave.estado = estado;

            await _context.Aeronaves.ReplaceOneAsync(a => a._id == id, aeronave);

            var vuelos = await _context.Vuelos
                .Find(v => v.aeronave != null && v.aeronave.aeronaveId == id)
                .ToListAsync();

            if (cambioMatricula)
            {
                foreach (var vuelo in vuelos)
                {
                    var vueloId = vuelo._id;

                    if (vuelo.aeronave != null)
                    {
                        vuelo.aeronave.matricula = nuevaMatricula;
                    }

                    await _context.Vuelos.ReplaceOneAsync(v => v._id == vueloId, vuelo);
                }
            }

            var pendientes = vuelos.Count(v => v.fechaOperacion >= DateTime.Today && v.estado != "CANCELADO" && v.estado != "COMPLETADO");
            var texto = "Cambios guardados para la aeronave " + nuevaMatricula + ".";

            if (estado == "NO_DISPONIBLE" && pendientes > 0)
            {
                texto += " La aeronave tiene " + pendientes + " vuelos próximos asignados; revise la programación.";
            }

            return RedirectToAction(nameof(Aeronaves), new { id, vista = "consultar", mensaje = texto });
        }

        public async Task<IActionResult> Gestion()
        {
            await LiberarReservasVencidasAsync();

            var usuarios = await _userManager.Users.ToListAsync();
            var rolesPorUsuario = new Dictionary<string, IList<string>>();
            var editables = new List<string>();

            foreach (var user in usuarios)
            {
                rolesPorUsuario[user.Id] = await _userManager.GetRolesAsync(user);

                if (PuedeEditar(user, rolesPorUsuario[user.Id]))
                {
                    editables.Add(user.Id);
                }
            }

            var pasajeros = await _context.Pasajeros
                .Find(Builders<Pasajero>.Filter.Empty)
                .SortBy(p => p.apellidos)
                .ToListAsync();

            var reservas = await _context.Reservas
                .Find(Builders<Reserva>.Filter.Empty)
                .SortByDescending(r => r.idSql)
                .ToListAsync();

            var asignaciones = await _context.Asignaciones
                .Find(Builders<Asignacion>.Filter.Empty)
                .ToListAsync();

            var compras = await _context.Compras
                .Find(Builders<Compra>.Filter.Empty)
                .ToListAsync();

            ViewBag.RolesPorUsuario = rolesPorUsuario;
            ViewBag.Editables = editables;
            ViewBag.Pasajeros = pasajeros;
            ViewBag.Reservas = reservas;
            ViewBag.Asignaciones = asignaciones;
            ViewBag.Vuelos = await DiccionarioVuelosAsync(asignaciones.Select(a => a.vueloId).Distinct().ToList());
            var comprasPorReserva = new Dictionary<string, Compra>();

            foreach (var compra in compras)
            {
                if (!comprasPorReserva.ContainsKey(compra.reservaId))
                {
                    comprasPorReserva[compra.reservaId] = compra;
                }
            }

            ViewBag.Compras = comprasPorReserva;
            return View(usuarios);
        }

        public async Task<IActionResult> Reportes()
        {
            await LiberarReservasVencidasAsync();

            var vuelos = await _context.Vuelos
                .Find(Builders<Vuelo>.Filter.Empty)
                .SortByDescending(v => v.fechaOperacion)
                .ThenBy(v => v.frecuencia.horaSalida)
                .ToListAsync();

            var asignacionesQueOcupan = await _context.ObtenerAsignacionesQueOcupanAsync(Builders<Asignacion>.Filter.Empty);
            Vuelo.CalcularOcupacion(vuelos, asignacionesQueOcupan);

            var reservas = await _context.Reservas
                .Find(Builders<Reserva>.Filter.Empty)
                .ToListAsync();

            var asignaciones = await _context.Asignaciones
                .Find(Builders<Asignacion>.Filter.Empty)
                .ToListAsync();

            var compras = await _context.Compras
                .Find(Builders<Compra>.Filter.Empty)
                .SortByDescending(c => c.fechaCompra)
                .ToListAsync();

            ViewBag.Reservas = reservas;
            ViewBag.Asignaciones = asignaciones;
            ViewBag.Compras = compras;
            ViewBag.Desde = (vuelos.Count > 0 ? vuelos[vuelos.Count - 1].fechaOperacion : DateTime.Today).ToString("yyyy-MM-dd");
            ViewBag.Hasta = (vuelos.Count > 0 ? vuelos[0].fechaOperacion : DateTime.Today).ToString("yyyy-MM-dd");
            ViewBag.Hora = DateTime.Now.ToString("dd/MM/yyyy HH:mm");
            return View(vuelos);
        }

        private async Task<bool> GenerarItinerarioAsync(DateTime fecha)
        {
            var referencia = "IT-" + fecha.ToString("yyyyMMdd");

            var existe = await _context.Itinerarios
                .Find(i => i.referencia == referencia)
                .AnyAsync();

            if (existe)
            {
                return false;
            }

            var dia = fecha.Date;
            var vuelos = await _context.Vuelos
                .Find(v => v.fechaOperacion == dia && v.estado != "CANCELADO")
                .ToListAsync();

            var tramos = new List<Vuelo>();
            var actual = vuelos
                .Where(v => v.ruta.origen.codigoIATA == "UIO")
                .OrderBy(v => v.frecuencia.horaSalida)
                .FirstOrDefault();

            for (var t = 1; t <= 4; t++)
            {
                if (actual != null)
                {
                    tramos.Add(actual);
                    var anterior = actual;

                    if (anterior.ruta.destino.codigoIATA == "UIO")
                    {
                        actual = null;
                    }
                    else
                    {
                        actual = vuelos
                            .Where(v => v.ruta.origen.codigoIATA == anterior.ruta.destino.codigoIATA && v.Salida >= anterior.Llegada.AddMinutes(60) && !tramos.Contains(v))
                            .OrderBy(v => v.frecuencia.horaSalida)
                            .FirstOrDefault();
                    }
                }
            }

            if (tramos.Count < 2 || tramos[tramos.Count - 1].ruta.destino.codigoIATA != "UIO")
            {
                return false;
            }

            var itinerarios = await _context.Itinerarios
                .Find(Builders<Itinerario>.Filter.Empty)
                .ToListAsync();

            var siguienteItinerario = 1;
            var siguienteTramo = 1;

            foreach (var itinerario in itinerarios)
            {
                if (itinerario.idSql >= siguienteItinerario)
                {
                    siguienteItinerario = itinerario.idSql + 1;
                }

                foreach (var tramo in itinerario.tramos)
                {
                    if (tramo.idSql >= siguienteTramo)
                    {
                        siguienteTramo = tramo.idSql + 1;
                    }
                }
            }

            var principal = Vuelo.DestinoPrincipal(tramos);
            var nombre = "Quito – " + principal.localidad + " – Quito";

            if (tramos.Count > 2)
            {
                nombre += " (escala en " + tramos[0].ruta.destino.localidad + ")";
            }

            var nuevo = new Itinerario
            {
                _id = ObjectId.GenerateNewId().ToString(),
                idSql = siguienteItinerario,
                referencia = referencia,
                nombre = nombre + " · " + fecha.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture),
                estado = "ACTIVO",
                tramos = new List<TramoItinerario>()
            };

            for (var t = 0; t < tramos.Count; t++)
            {
                nuevo.tramos.Add(new TramoItinerario { idSql = siguienteTramo + t, orden = t + 1, vueloId = tramos[t]._id });
            }

            await _context.Itinerarios.InsertOneAsync(nuevo);
            return true;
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

        private bool PuedeEditar(IdentityUser user, IList<string> rolesDelUsuario)
        {
            if (user.Id == _userManager.GetUserId(User))
            {
                return false;
            }

            if (User.IsInRole("Superusuario"))
            {
                return true;
            }

            return !rolesDelUsuario.Contains("Superusuario") && !rolesDelUsuario.Contains("Administrador");
        }

        private async Task<bool> AeronaveConConflictoAsync(string aeronaveId, DateTime fecha, string horaSalida, string horaLlegada, string vueloId)
        {
            var dia = fecha.Date;
            var vuelosDia = await _context.Vuelos
                .Find(v => v.fechaOperacion == dia && v.estado != "CANCELADO")
                .ToListAsync();

            var salida = TimeSpan.Parse(horaSalida);
            var llegada = TimeSpan.Parse(horaLlegada);
            var margen = TimeSpan.FromMinutes(60);

            foreach (var otro in vuelosDia)
            {
                if (otro._id != vueloId && otro.aeronave != null && otro.aeronave.aeronaveId == aeronaveId)
                {
                    var otraSalida = TimeSpan.Parse(otro.frecuencia.horaSalida);
                    var otraLlegada = TimeSpan.Parse(otro.frecuencia.horaLlegada);

                    if (salida < otraLlegada + margen && otraSalida < llegada + margen)
                    {
                        return true;
                    }
                }
            }

            return false;
        }
    }
}
