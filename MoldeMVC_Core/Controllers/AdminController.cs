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
            ViewBag.Generar = new Vuelo
            {
                fechaDesde = DateTime.Today.AddDays(Vuelo.DiasAnticipacionGeneracion),
                fechaHasta = DateTime.Today.AddDays(Vuelo.DiasAnticipacionGeneracion + 30)
            };
            return View(vuelos);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Superusuario,Administrador")]
        public async Task<IActionResult> GenerarVuelos([Bind("fechaDesde,fechaHasta")] Vuelo form)
        {
            var error = form.ErrorRangoGeneracion(DateTime.Today);

            if (error != "")
            {
                return RedirectToAction(nameof(Vuelos), new
                {
                    desde = form.fechaDesde == null ? null : form.fechaDesde.Value.ToString("yyyy-MM-dd"),
                    hasta = form.fechaHasta == null ? null : form.fechaHasta.Value.ToString("yyyy-MM-dd"),
                    mensaje = error
                });
            }

            var fechaDesde = form.fechaDesde!.Value.Date;
            var fechaHasta = form.fechaHasta!.Value.Date;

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

            foreach (var fecha in Vuelo.DiasDelRango(fechaDesde, fechaHasta))
            {
                var fechaVuelo = fecha;

                foreach (var ruta in rutas)
                {
                    foreach (var frecuencia in ruta.frecuencias.Where(f => f.activa && f.OperaEnFecha(fechaVuelo)))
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
            var aeronaves = await CargarAeronavesAsync(id, vista, mensaje);
            return View(aeronaves);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Superusuario,Administrador")]
        public async Task<IActionResult> ActualizarAeronave(string id, [Bind("_id,matricula,estado")] Aeronave form)
        {
            if (string.IsNullOrEmpty(id) || !ObjectId.TryParse(id, out _) || id != form._id)
            {
                return NotFound();
            }

            ModelState.Remove("_id");
            ModelState.Remove("modelo");
            ModelState.Remove("asientos");

            var aeronave = await _context.Aeronaves
                .Find(a => a._id == id)
                .FirstOrDefaultAsync();

            if (aeronave == null)
            {
                return NotFound();
            }

            var nuevaMatricula = (form.matricula ?? "").Trim().ToUpper();
            var estado = form.estado;

            var repetida = await _context.Aeronaves
                .Find(a => a.matricula == nuevaMatricula && a._id != id)
                .AnyAsync();

            if (repetida)
            {
                ModelState.AddModelError("matricula", "La matrícula " + nuevaMatricula + " ya está registrada.");
            }

            var existeEstado = await _context.Catalogos
                .Find(c => c.tipo == "EstadoAeronave" && c.codigo == estado)
                .AnyAsync();

            if (!string.IsNullOrEmpty(estado) && !existeEstado)
            {
                ModelState.AddModelError("estado", "Seleccione un estado operativo válido.");
            }

            if (!ModelState.IsValid)
            {
                var lista = await CargarAeronavesAsync(id, "estado", null);
                return View("Aeronaves", lista);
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

            var vuelos = await DiccionarioVuelosAsync(asignaciones.Select(a => a.vueloId).Distinct().ToList());
            var comprasPorReserva = new Dictionary<string, Compra>();

            foreach (var compra in compras)
            {
                if (!comprasPorReserva.ContainsKey(compra.reservaId))
                {
                    comprasPorReserva[compra.reservaId] = compra;
                }
            }

            var historial = new Dictionary<string, string>();

            foreach (var usuario in usuarios)
            {
                var reservasUsuario = reservas.Where(r => r.usuarioId == usuario.Id).ToList();
                var pagadas = reservasUsuario.Count(r => comprasPorReserva.ContainsKey(r._id) && comprasPorReserva[r._id].estado == "PAGADA");

                historial[usuario.Id] = reservasUsuario.Any()
                    ? "Reservas " + string.Join(", ", reservasUsuario.Select(r => r.codigoReserva)) + " · " + pagadas + " compras pagadas"
                    : "Sin operaciones comerciales";
            }

            var reservasPorPasajero = new Dictionary<string, int>();

            foreach (var pasajero in pasajeros)
            {
                reservasPorPasajero[pasajero._id] = asignaciones
                    .Where(a => a.pasajeroId == pasajero._id)
                    .Select(a => a.reservaId)
                    .Distinct()
                    .Count();
            }

            var documentos = new Dictionary<string, string>();

            foreach (var reserva in reservas)
            {
                reserva.CalcularDetalle(asignaciones, vuelos);
                documentos[reserva._id] = string.Join(" ", pasajeros
                    .Where(p => asignaciones.Any(a => a.reservaId == reserva._id && a.pasajeroId == p._id))
                    .Select(p => p.numeroDocumento));
            }

            ViewBag.RolesPorUsuario = rolesPorUsuario;
            ViewBag.Editables = editables;
            ViewBag.Pasajeros = pasajeros;
            ViewBag.Reservas = reservas;
            ViewBag.Compras = comprasPorReserva;
            ViewBag.Historial = historial;
            ViewBag.ReservasPorPasajero = reservasPorPasajero;
            ViewBag.Documentos = documentos;
            ViewBag.NombresUsuarios = usuarios.ToDictionary(u => u.Id, u => u.UserName ?? u.Id);
            return View(usuarios);
        }

        public async Task<IActionResult> Reportes(string? consulta, DateTime? desde, DateTime? hasta, string? ruta, string? aeronave, string? estado)
        {
            await LiberarReservasVencidasAsync();

            var fechaDesde = desde == null ? DateTime.Today.AddDays(-30) : desde.Value.Date;
            var fechaHasta = hasta == null ? DateTime.Today.AddDays(30) : hasta.Value.Date;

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

            var inicio = fechaDesde;
            var fin = fechaHasta;

            var vuelos = await _context.Vuelos
                .Find(v => v.fechaOperacion >= inicio && v.fechaOperacion <= fin)
                .SortByDescending(v => v.fechaOperacion)
                .ThenBy(v => v.frecuencia.horaSalida)
                .ToListAsync();

            var rutas = await _context.Rutas
                .Find(Builders<Ruta>.Filter.Empty)
                .SortBy(r => r.idSql)
                .ToListAsync();

            var aeronaves = await _context.Aeronaves
                .Find(Builders<Aeronave>.Filter.Empty)
                .SortBy(a => a.matricula)
                .ToListAsync();

            if (!string.IsNullOrEmpty(ruta))
            {
                vuelos = vuelos.Where(v => v.ruta.origen.codigoIATA + "-" + v.ruta.destino.codigoIATA == ruta).ToList();
            }

            if (!string.IsNullOrEmpty(aeronave))
            {
                vuelos = vuelos.Where(v => v.aeronave != null && v.aeronave.matricula == aeronave).ToList();
            }

            if (!string.IsNullOrEmpty(estado))
            {
                vuelos = vuelos.Where(v => v.estado == estado).ToList();
            }

            var asignacionesQueOcupan = await _context.ObtenerAsignacionesQueOcupanAsync(
                Builders<Asignacion>.Filter.In(a => a.vueloId, vuelos.Select(v => v._id)));
            Vuelo.CalcularOcupacion(vuelos, asignacionesQueOcupan);

            var finDia = fin.AddDays(1);

            var reservas = await _context.Reservas
                .Find(r => r.fechaCreacion >= inicio && r.fechaCreacion < finDia)
                .ToListAsync();

            var reservaIds = reservas.Select(r => r._id).ToList();
            var asignaciones = await _context.Asignaciones
                .Find(a => reservaIds.Contains(a.reservaId))
                .ToListAsync();

            var compras = await _context.Compras
                .Find(c => c.pagos.Any(p => p.fechaPago >= inicio && p.fechaPago < finDia))
                .SortByDescending(c => c.fechaCompra)
                .ToListAsync();

            var todasLasReservas = await _context.Reservas
                .Find(Builders<Reserva>.Filter.Empty)
                .ToListAsync();

            var capacidadTotal = 0;
            var ocupadosTotal = 0;

            foreach (var vuelo in vuelos.Where(v => v.aeronave != null))
            {
                capacidadTotal += vuelo.Capacidad ?? 0;
                ocupadosTotal += vuelo.AsientosOcupados;
            }

            var estadosReserva = new[] { "CONFIRMADA", "PENDIENTE", "CANCELADA", "EXPIRADA" };
            var reservasPorEstado = new Dictionary<string, int>();
            var pasajerosPorEstado = new Dictionary<string, int>();
            var porcentajePorEstado = new Dictionary<string, double>();

            foreach (var estadoReserva in estadosReserva)
            {
                var idsEstado = reservas.Where(r => r.estado == estadoReserva).Select(r => r._id).ToList();

                reservasPorEstado[estadoReserva] = idsEstado.Count;
                pasajerosPorEstado[estadoReserva] = asignaciones
                    .Where(a => idsEstado.Contains(a.reservaId))
                    .Select(a => a.reservaId + a.pasajeroId)
                    .Distinct()
                    .Count();
                porcentajePorEstado[estadoReserva] = reservas.Count == 0 ? 0 : idsEstado.Count * 100.0 / reservas.Count;
            }

            var pagosEnRango = 0;

            foreach (var compra in compras)
            {
                compra.pagos = compra.pagos.Where(p => p.fechaPago >= inicio && p.fechaPago < finDia).ToList();
                pagosEnRango += compra.pagos.Count;
            }

            ViewBag.Consulta = consulta == "reservas" || consulta == "compras" ? consulta : "ocupacion";
            ViewBag.Desde = fechaDesde.ToString("yyyy-MM-dd");
            ViewBag.Hasta = fechaHasta.ToString("yyyy-MM-dd");
            ViewBag.Ruta = ruta ?? "";
            ViewBag.Aeronave = aeronave ?? "";
            ViewBag.Estado = estado ?? "";
            ViewBag.Rutas = rutas;
            ViewBag.Aeronaves = aeronaves;
            ViewBag.CodigosReserva = todasLasReservas.ToDictionary(r => r._id, r => r.codigoReserva ?? "");
            ViewBag.Compras = compras;
            ViewBag.CapacidadTotal = capacidadTotal;
            ViewBag.OcupadosTotal = ocupadosTotal;
            ViewBag.PorcentajeOcupacion = capacidadTotal == 0 ? 0 : ocupadosTotal * 100.0 / capacidadTotal;
            ViewBag.ReservasPorEstado = reservasPorEstado;
            ViewBag.PasajerosPorEstado = pasajerosPorEstado;
            ViewBag.PorcentajePorEstado = porcentajePorEstado;
            ViewBag.PagosEnRango = pagosEnRango;
            ViewBag.Hora = DateTime.Now.ToString("dd/MM/yyyy HH:mm");
            return View(vuelos);
        }

        private async Task<List<Aeronave>> CargarAeronavesAsync(string? id, string? vista, string? mensaje)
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
            ViewBag.ProximosSeleccionada = seleccionada == null ? 0 : proximos.Count(v => v.aeronave != null && v.aeronave.aeronaveId == seleccionada._id);
            ViewBag.Vista = vista == "estado" || vista == "asignaciones" ? vista : "consultar";
            ViewBag.Estados = estados;
            ViewBag.Mensaje = mensaje;
            return aeronaves;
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

            foreach (var vuelo in vuelos.OrderBy(v => v.frecuencia.horaSalida))
            {
                var anterior = tramos.LastOrDefault();
                var regresoAQuito = anterior != null && anterior.ruta.destino.codigoIATA == "UIO";

                if (tramos.Count < Itinerario.MaximoTramos && !regresoAQuito)
                {
                    if (anterior == null ? vuelo.ruta.origen.codigoIATA == "UIO" : Itinerario.ConexionValida(anterior, vuelo))
                    {
                        tramos.Add(vuelo);
                    }
                }
            }

            if (tramos.Count < 2 || tramos[tramos.Count - 1].ruta.destino.codigoIATA != "UIO" || !Itinerario.TramosContinuos(tramos))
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

            var orden = 0;

            foreach (var tramo in tramos)
            {
                nuevo.tramos.Add(new TramoItinerario { idSql = siguienteTramo + orden, orden = orden + 1, vueloId = tramo._id });
                orden++;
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

            foreach (var otro in vuelosDia)
            {
                if (otro._id != vueloId && otro.aeronave != null && otro.aeronave.aeronaveId == aeronaveId
                    && Vuelo.HorariosEnConflicto(horaSalida, horaLlegada, otro.frecuencia.horaSalida, otro.frecuencia.horaLlegada))
                {
                    return true;
                }
            }

            return false;
        }
    }
}
