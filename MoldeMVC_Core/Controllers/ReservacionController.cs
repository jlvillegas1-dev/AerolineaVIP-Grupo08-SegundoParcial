using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using MongoDB.Bson;
using MongoDB.Driver;
using MoldeMVC_Core.Data;
using MoldeMVC_Core.Models;

namespace MoldeMVC_Core.Controllers
{
    [Authorize(Roles = "Superusuario,Administrador,Counter,Cliente")]
    public class ReservacionController : Controller
    {
        private readonly AerolineaMongoContext _context;
        private readonly UserManager<IdentityUser> _userManager;
        private readonly ILogger<ReservacionController> _logger;

        public ReservacionController(AerolineaMongoContext context, UserManager<IdentityUser> userManager, ILogger<ReservacionController> logger)
        {
            _context = context;
            _userManager = userManager;
            _logger = logger;
        }

        public async Task<IActionResult> SeleccionAsiento(string id, int pasajeros)
        {
            var ids = await IdsDeOpcionAsync(id);

            if (ids.Count == 0)
            {
                return NotFound();
            }

            var mismosVuelos = string.Join(",", VuelosSesion()) == string.Join(",", ids);

            if (pasajeros == 0 && mismosVuelos)
            {
                pasajeros = CantidadSesion();
            }

            if (pasajeros < 1 || pasajeros > 7)
            {
                pasajeros = 1;
            }

            var lista = await VuelosPorIdsAsync(ids);

            if (lista.Count != ids.Count)
            {
                return NotFound();
            }

            if (lista.Any(v => !v.Comercializable))
            {
                return RedirectToAction("Buscar", "Busqueda", new { mensaje = "El vuelo seleccionado ya no está disponible para la venta." });
            }

            if (!mismosVuelos || CantidadSesion() != pasajeros)
            {
                HttpContext.Session.Clear();
            }

            GuardarVuelosSesion(ids);
            HttpContext.Session.SetString("CompraOpcion", id);
            HttpContext.Session.SetString("CompraCantidad", pasajeros.ToString());

            await PrepararSeleccionAsync(lista, pasajeros);
            return View(lista);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SeleccionAsiento(int[] asientos)
        {
            var ids = VuelosSesion();
            var cantidad = CantidadSesion();

            if (ids.Count == 0 || cantidad < 1)
            {
                return RedirectToAction("Buscar", "Busqueda");
            }

            var lista = await VuelosPorIdsAsync(ids);

            if (lista.Count != ids.Count)
            {
                return RedirectToAction("Buscar", "Busqueda");
            }

            var codigos = await CodigosPorVueloAsync(lista);

            if (asientos.Length != lista.Count * cantidad)
            {
                ModelState.AddModelError("", "Falta asignar asiento a uno de los pasajeros.");
            }

            if (ModelState.IsValid)
            {
                for (var t = 1; t <= lista.Count; t++)
                {
                    var vuelo = lista[t - 1];
                    var asignacionesQueOcupan = await _context.ObtenerAsignacionesQueOcupanAsync(
                        Builders<Asignacion>.Filter.Eq(a => a.vueloId, vuelo._id));
                    var usados = new List<int>();

                    for (var p = 1; p <= cantidad; p++)
                    {
                        var numero = asientos[(t - 1) * cantidad + (p - 1)];
                        var codigo = Asignacion.CodigoAsiento(codigos, vuelo._id, numero);

                        if (!codigos.ContainsKey(vuelo._id + "-" + numero))
                        {
                            ModelState.AddModelError("", "El asiento " + numero + " no existe en la aeronave del tramo " + t + ".");
                        }
                        else if (usados.Contains(numero))
                        {
                            ModelState.AddModelError("", "El asiento " + codigo + " del tramo " + t + " está elegido para dos pasajeros.");
                        }
                        else if (asignacionesQueOcupan.Any(a => a.numeroAsiento == numero))
                        {
                            ModelState.AddModelError("", "El asiento " + codigo + " del tramo " + t + " ya no está disponible. Elija otro asiento.");
                        }

                        usados.Add(numero);
                    }
                }
            }

            if (!ModelState.IsValid)
            {
                await PrepararSeleccionAsync(lista, cantidad);
                return View(lista);
            }

            GuardarAsientosSesion(asientos, lista.Count, cantidad);
            return RedirectToAction(nameof(Pasajeros));
        }

        public async Task<IActionResult> Pasajeros()
        {
            var ids = VuelosSesion();
            var cantidad = CantidadSesion();
            var asientos = AsientosSesion();

            if (ids.Count == 0 || cantidad < 1)
            {
                return RedirectToAction("Buscar", "Busqueda");
            }

            if (asientos.Count != ids.Count * cantidad)
            {
                return RedirectToAction(nameof(SeleccionAsiento), new { id = HttpContext.Session.GetString("CompraOpcion"), pasajeros = cantidad });
            }

            var lista = await VuelosPorIdsAsync(ids);
            var guardados = PasajerosSesion();
            var pasajeros = new List<Pasajero>();

            for (var p = 1; p <= cantidad; p++)
            {
                if (p <= guardados.Count)
                {
                    pasajeros.Add(guardados[p - 1]);
                }
                else
                {
                    pasajeros.Add(new Pasajero { tipoDocumento = new TipoDocumento { codigo = "CEDULA", descripcion = "Cédula de identidad" } });
                }
            }

            await PrepararPasajerosAsync(lista, asientos, cantidad);
            return View(pasajeros);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Pasajeros(List<Pasajero> pasajeros)
        {
            var ids = VuelosSesion();
            var cantidad = CantidadSesion();
            var asientos = AsientosSesion();

            if (ids.Count == 0 || cantidad < 1 || asientos.Count != ids.Count * cantidad)
            {
                return RedirectToAction("Buscar", "Busqueda");
            }

            var lista = await VuelosPorIdsAsync(ids);
            var tipos = await _context.Catalogos
                .Find(c => c.tipo == "TipoDocumentoIdentidad")
                .ToListAsync();

            if (pasajeros.Count != cantidad)
            {
                ModelState.AddModelError("", "Complete y guarde los datos de todos los pasajeros.");
            }

            for (var i = 0; i < pasajeros.Count; i++)
            {
                var pasajero = pasajeros[i];
                var prefijo = "[" + i + "].";

                ModelState.Remove(prefijo + "_id");
                ModelState.Remove(prefijo + "tipoDocumento.descripcion");

                if (pasajero.tipoDocumento == null)
                {
                    pasajero.tipoDocumento = new TipoDocumento { codigo = "", descripcion = "" };
                }

                var codigo = pasajero.tipoDocumento.codigo;
                var numero = pasajero.numeroDocumento;
                var tipo = tipos.FirstOrDefault(x => x.codigo == codigo);

                if (tipo == null)
                {
                    ModelState.AddModelError(prefijo + "tipoDocumento.codigo", "Seleccione el tipo de documento.");
                }
                else
                {
                    pasajero.tipoDocumento.descripcion = tipo.descripcion;
                }

                if (codigo == "CEDULA" && !string.IsNullOrEmpty(numero) && !pasajero.CedulaValida(numero))
                {
                    ModelState.AddModelError(prefijo + "numeroDocumento", "Cédula inválida " + numero);
                }

                var repetido = false;

                for (var j = 0; j < i; j++)
                {
                    if (pasajeros[j].tipoDocumento != null && pasajeros[j].tipoDocumento.codigo == codigo && pasajeros[j].numeroDocumento == numero)
                    {
                        repetido = true;
                    }
                }

                if (!string.IsNullOrEmpty(numero) && repetido)
                {
                    ModelState.AddModelError(prefijo + "numeroDocumento", "Este documento ya está registrado para otro pasajero de esta reserva.");
                }

                if (pasajero.fechaNacimiento != null && (pasajero.fechaNacimiento.Value.Date > DateTime.Today || pasajero.fechaNacimiento.Value.Year < 1900))
                {
                    ModelState.AddModelError(prefijo + "fechaNacimiento", "La fecha debe ser posterior a 01/01/1900 y no puede ser futura.");
                }
            }

            if (!ModelState.IsValid)
            {
                await PrepararPasajerosAsync(lista, asientos, cantidad);
                return View(pasajeros);
            }

            foreach (var pasajero in pasajeros)
            {
                pasajero.numeroDocumento = pasajero.numeroDocumento.Trim().ToUpper();
                pasajero.nombres = pasajero.nombres.Trim();
                pasajero.apellidos = pasajero.apellidos.Trim();
            }

            GuardarPasajerosSesion(pasajeros);
            return RedirectToAction(nameof(Confirmar));
        }

        public async Task<IActionResult> Confirmar()
        {
            var ids = VuelosSesion();
            var cantidad = CantidadSesion();
            var asientos = AsientosSesion();
            var pasajeros = PasajerosSesion();

            if (ids.Count == 0 || cantidad < 1)
            {
                return RedirectToAction("Buscar", "Busqueda");
            }

            if (asientos.Count != ids.Count * cantidad)
            {
                return RedirectToAction(nameof(SeleccionAsiento), new { id = HttpContext.Session.GetString("CompraOpcion"), pasajeros = cantidad });
            }

            if (pasajeros.Count != cantidad)
            {
                return RedirectToAction(nameof(Pasajeros));
            }

            var lista = await VuelosPorIdsAsync(ids);
            await PrepararConfirmacionAsync(lista, asientos, cantidad);
            return View(pasajeros);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Confirmar(string? accion, bool aceptaCondiciones)
        {
            var ids = VuelosSesion();
            var cantidad = CantidadSesion();
            var asientos = AsientosSesion();
            var pasajeros = PasajerosSesion();

            if (ids.Count == 0 || cantidad < 1 || asientos.Count != ids.Count * cantidad || pasajeros.Count != cantidad)
            {
                return RedirectToAction(nameof(MisReservas));
            }

            var lista = await VuelosPorIdsAsync(ids);

            if (lista.Count != ids.Count)
            {
                return RedirectToAction("Buscar", "Busqueda");
            }

            if (!aceptaCondiciones)
            {
                ModelState.AddModelError("aceptaCondiciones", "Debes aceptar las condiciones de la reserva.");
            }

            var usuarioId = _userManager.GetUserId(User);

            if (string.IsNullOrEmpty(usuarioId))
            {
                return Challenge();
            }

            await LiberarReservasVencidasAsync();

            var codigos = await CodigosPorVueloAsync(lista);
            var errores = new List<string>();

            foreach (var vuelo in lista)
            {
                if (!vuelo.Comercializable)
                {
                    errores.Add("El vuelo " + vuelo.CodigoTexto + " ya no está disponible para la venta.");
                }
            }

            var reservasUsuario = await _context.Reservas
                .Find(r => r.usuarioId == usuarioId && (r.estado == "PENDIENTE" || r.estado == "CONFIRMADA"))
                .ToListAsync();

            var reservaIds = reservasUsuario.Select(r => r._id).ToList();

            var asignacionesUsuario = await _context.ObtenerAsignacionesQueOcupanAsync(
                Builders<Asignacion>.Filter.And(
                    Builders<Asignacion>.Filter.In(a => a.reservaId, reservaIds),
                    Builders<Asignacion>.Filter.In(a => a.vueloId, ids)));

            foreach (var asignacion in asignacionesUsuario)
            {
                var reserva = reservasUsuario.First(r => r._id == asignacion.reservaId);
                var vuelo = lista.First(v => v._id == asignacion.vueloId);
                errores.Add("Ya tienes la reserva activa " + reserva.codigoReserva + " para el vuelo " + vuelo.CodigoTexto + ".");
            }

            for (var t = 1; t <= lista.Count; t++)
            {
                var vuelo = lista[t - 1];
                var asignacionesQueOcupan = await _context.ObtenerAsignacionesQueOcupanAsync(
                    Builders<Asignacion>.Filter.Eq(a => a.vueloId, vuelo._id));
                Vuelo.CalcularOcupacion(new List<Vuelo> { vuelo }, asignacionesQueOcupan);
                var capacidad = vuelo.Capacidad ?? 0;

                if ((vuelo.AsientosDisponibles ?? 0) < cantidad)
                {
                    errores.Add("El vuelo " + vuelo.CodigoTexto + " no tiene asientos suficientes: la capacidad máxima es de " + capacidad + " asientos.");
                }

                for (var p = 1; p <= cantidad; p++)
                {
                    var numero = asientos[t + "-" + p];

                    if (asignacionesQueOcupan.Any(a => a.numeroAsiento == numero))
                    {
                        errores.Add("El asiento " + Asignacion.CodigoAsiento(codigos, vuelo._id, numero) + " del vuelo " + vuelo.CodigoTexto + " ya no está disponible. Elija otro asiento.");
                    }
                }
            }

            var existentes = new List<Pasajero?>();

            foreach (var pasajero in pasajeros)
            {
                var tipo = pasajero.tipoDocumento.codigo;
                var numero = pasajero.numeroDocumento;

                var existente = await _context.Pasajeros
                    .Find(x => x.tipoDocumento.codigo == tipo && x.numeroDocumento == numero)
                    .FirstOrDefaultAsync();

                existentes.Add(existente);

                if (existente != null)
                {
                    var existenteId = existente._id;

                    var asientosPasajero = await _context.ObtenerAsignacionesQueOcupanAsync(
                        Builders<Asignacion>.Filter.And(
                            Builders<Asignacion>.Filter.Eq(a => a.pasajeroId, existenteId),
                            Builders<Asignacion>.Filter.In(a => a.vueloId, ids)));

                    if (asientosPasajero.Count > 0)
                    {
                        errores.Add("El pasajero " + existente.NombreCompleto + " ya tiene un asiento en uno de los vuelos seleccionados.");
                    }
                }
            }

            foreach (var error in errores.Distinct())
            {
                ModelState.AddModelError("", error);
            }

            if (!ModelState.IsValid)
            {
                await PrepararConfirmacionAsync(lista, asientos, cantidad);
                return View(pasajeros);
            }

            try
            {
                var ultimoPasajero = await _context.Pasajeros
                    .Find(Builders<Pasajero>.Filter.Empty)
                    .SortByDescending(p => p.idSql)
                    .FirstOrDefaultAsync();

                var siguientePasajero = ultimoPasajero == null ? 1 : ultimoPasajero.idSql + 1;
                var pasajeroIds = new List<string>();

                for (var i = 0; i < pasajeros.Count; i++)
                {
                    var existente = existentes[i];

                    if (existente != null)
                    {
                        pasajeroIds.Add(existente._id);
                    }
                    else
                    {
                        var nuevo = pasajeros[i];
                        nuevo._id = ObjectId.GenerateNewId().ToString();
                        nuevo.idSql = siguientePasajero;
                        nuevo.fechaRegistro = DateTime.Now;
                        siguientePasajero++;

                        await _context.Pasajeros.InsertOneAsync(nuevo);
                        pasajeroIds.Add(nuevo._id);
                    }
                }

                var ultimaReserva = await _context.Reservas
                    .Find(Builders<Reserva>.Filter.Empty)
                    .SortByDescending(r => r.idSql)
                    .FirstOrDefaultAsync();

                var reservas = new Reserva
                {
                    _id = ObjectId.GenerateNewId().ToString(),
                    idSql = ultimaReserva == null ? 1 : ultimaReserva.idSql + 1,
                    usuarioId = usuarioId,
                    fechaCreacion = DateTime.Now,
                    fechaExpiracion = DateTime.Now.AddMinutes(60),
                    estado = "PENDIENTE",
                    motivoCancelacion = null
                };

                reservas.codigoReserva = "RV" + reservas.idSql.ToString("D8");

                await _context.Reservas.InsertOneAsync(reservas);

                var ultimaAsignacion = await _context.Asignaciones
                    .Find(Builders<Asignacion>.Filter.Empty)
                    .SortByDescending(a => a.idSql)
                    .FirstOrDefaultAsync();

                var siguienteAsignacion = ultimaAsignacion == null ? 1 : ultimaAsignacion.idSql + 1;

                for (var t = 1; t <= lista.Count; t++)
                {
                    for (var p = 1; p <= cantidad; p++)
                    {
                        var asignaciones = new Asignacion
                        {
                            _id = ObjectId.GenerateNewId().ToString(),
                            idSql = siguienteAsignacion,
                            reservaId = reservas._id,
                            pasajeroId = pasajeroIds[p - 1],
                            vueloId = lista[t - 1]._id,
                            numeroAsiento = asientos[t + "-" + p],
                            importeTramo = lista[t - 1].ruta.tarifaReferencial,
                            estado = "PENDIENTE",
                            fechaAsignacion = DateTime.Now,
                            checkIn = null
                        };

                        siguienteAsignacion++;
                        await _context.Asignaciones.InsertOneAsync(asignaciones);
                    }
                }

                HttpContext.Session.Clear();

                if (accion == "pagar")
                {
                    return RedirectToAction("Pagar", "Compra", new { id = reservas._id });
                }

                return RedirectToAction("Confirmacion", "Compra", new { id = reservas._id });
            }
            catch (MongoWriteException ex)
            {
                _logger.LogError(ex, "Error de base de datos al registrar la reserva.");
                ModelState.AddModelError("", "No se pudo registrar la reserva. Verifique los datos ingresados.");
                await PrepararConfirmacionAsync(lista, asientos, cantidad);
                return View(pasajeros);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error inesperado al registrar la reserva.");
                ModelState.AddModelError("", "Ocurrió un error inesperado al registrar la reserva.");
                await PrepararConfirmacionAsync(lista, asientos, cantidad);
                return View(pasajeros);
            }
        }

        public async Task<IActionResult> MisReservas()
        {
            await LiberarReservasVencidasAsync();

            var usuarioId = _userManager.GetUserId(User);
            var reservas = await _context.Reservas
                .Find(r => r.usuarioId == usuarioId)
                .SortByDescending(r => r.fechaCreacion)
                .ToListAsync();

            var reservaIds = reservas.Select(r => r._id).ToList();
            var asignaciones = await _context.Asignaciones
                .Find(a => reservaIds.Contains(a.reservaId))
                .ToListAsync();

            var compras = await _context.Compras
                .Find(c => reservaIds.Contains(c.reservaId))
                .ToListAsync();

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
            return View(reservas);
        }

        public async Task<IActionResult> Gestionar(string id, string? mensaje)
        {
            if (string.IsNullOrEmpty(id) || !ObjectId.TryParse(id, out _))
            {
                return NotFound();
            }

            await LiberarReservasVencidasAsync();

            var reservas = await _context.Reservas
                .Find(r => r._id == id)
                .FirstOrDefaultAsync();

            if (reservas == null)
            {
                return NotFound();
            }

            if (reservas.usuarioId != _userManager.GetUserId(User) && !PuedeVerTodo())
            {
                return Forbid();
            }

            await CargarGestionAsync(reservas);

            if (mensaje == "cancelada")
            {
                ViewBag.Mensaje = "Reserva " + reservas.codigoReserva + " cancelada. Los asientos de la reserva quedaron disponibles.";
            }

            return View(reservas);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Cancelar(string id, string? motivo)
        {
            if (string.IsNullOrEmpty(id) || !ObjectId.TryParse(id, out _))
            {
                return NotFound();
            }

            var reservas = await _context.Reservas
                .Find(r => r._id == id)
                .FirstOrDefaultAsync();

            if (reservas == null)
            {
                return NotFound();
            }

            if (reservas.usuarioId != _userManager.GetUserId(User))
            {
                return Forbid();
            }

            var texto = (motivo ?? "").Trim();

            if (reservas.estado != "PENDIENTE" && reservas.estado != "CONFIRMADA")
            {
                ModelState.AddModelError("", "La reserva " + reservas.codigoReserva + " no se puede cancelar porque está " + reservas.estado.ToLower() + ".");
            }

            if (texto.Length < 10 || texto.Length > 300)
            {
                ModelState.AddModelError("motivo", "El motivo debe tener entre 10 y 300 caracteres.");
            }

            var asignaciones = await _context.Asignaciones
                .Find(a => a.reservaId == id)
                .ToListAsync();

            var vuelos = await DiccionarioVuelosAsync(asignaciones.Select(a => a.vueloId).Distinct().ToList());

            if (asignaciones.Any(a => vuelos.ContainsKey(a.vueloId) && vuelos[a.vueloId].Salida <= DateTime.Now))
            {
                ModelState.AddModelError("", "No se puede cancelar una reserva cuyo vuelo ya salió.");
            }

            if (asignaciones.Any(a => a.checkIn != null && a.checkIn.estado == "COMPLETADO"))
            {
                ModelState.AddModelError("", "No se puede cancelar una reserva con check-in realizado.");
            }

            if (!ModelState.IsValid)
            {
                await CargarGestionAsync(reservas);
                ViewBag.Motivo = texto;
                return View("Gestionar", reservas);
            }

            try
            {
                reservas.estado = "CANCELADA";
                reservas.motivoCancelacion = texto;
                reservas.fechaExpiracion = null;

                await _context.Reservas.ReplaceOneAsync(r => r._id == id, reservas);

                var asignacionesQueOcupan = await _context.ObtenerAsignacionesQueOcupanAsync(
                    Builders<Asignacion>.Filter.Eq(a => a.reservaId, id));

                foreach (var asignacion in asignacionesQueOcupan)
                {
                    var asignacionId = asignacion._id;
                    asignacion.estado = "CANCELADA";

                    if (asignacion.checkIn != null)
                    {
                        asignacion.checkIn.estado = "ANULADO";
                    }

                    await _context.Asignaciones.ReplaceOneAsync(a => a._id == asignacionId, asignacion);
                }

                var compra = await _context.Compras
                    .Find(c => c.reservaId == id)
                    .FirstOrDefaultAsync();

                if (compra != null && compra.estado != "ANULADA")
                {
                    if (compra.estado == "PAGADA")
                    {
                        foreach (var pago in compra.pagos.Where(p => p.estado == "APROBADO"))
                        {
                            pago.estado = "REVERSADO";
                            pago.mensajeResultado = "Pago reversado por cancelación.";
                        }

                        foreach (var comprobante in compra.comprobantes.Where(c => c.tipo == "CONFIRMACION" && c.estado == "EMITIDO"))
                        {
                            comprobante.estado = "ANULADO";
                        }

                        var todas = await _context.Compras
                            .Find(Builders<Compra>.Filter.Empty)
                            .ToListAsync();

                        var notas = 1;
                        var siguienteComprobante = 1;

                        foreach (var otra in todas)
                        {
                            foreach (var comprobante in otra.comprobantes)
                            {
                                if (comprobante.tipo == "NOTA_CREDITO")
                                {
                                    notas++;
                                }

                                if (comprobante.idSql >= siguienteComprobante)
                                {
                                    siguienteComprobante = comprobante.idSql + 1;
                                }
                            }
                        }

                        compra.comprobantes.Add(new ComprobanteCompra
                        {
                            idSql = siguienteComprobante,
                            tipo = "NOTA_CREDITO",
                            numero = "NC-" + notas.ToString("D6"),
                            fechaEmision = DateTime.Now,
                            estado = "EMITIDO"
                        });
                    }

                    var compraId = compra._id;
                    compra.estado = "ANULADA";
                    await _context.Compras.ReplaceOneAsync(c => c._id == compraId, compra);
                }

                return RedirectToAction(nameof(Gestionar), new { id, mensaje = "cancelada" });
            }
            catch (MongoWriteException ex)
            {
                _logger.LogError(ex, "Error de base de datos al cancelar la reserva {ReservaId}.", id);
                ModelState.AddModelError("", "No se pudo cancelar la reserva. Intente nuevamente.");
                await CargarGestionAsync(reservas);
                return View("Gestionar", reservas);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error inesperado al cancelar la reserva {ReservaId}.", id);
                ModelState.AddModelError("", "Ocurrió un error inesperado al cancelar la reserva.");
                await CargarGestionAsync(reservas);
                return View("Gestionar", reservas);
            }
        }

        private int NumeroSesion(string clave)
        {
            var valor = HttpContext.Session.GetString(clave);

            if (string.IsNullOrEmpty(valor))
            {
                return 0;
            }

            return int.Parse(valor);
        }

        private void GuardarVuelosSesion(List<string> ids)
        {
            HttpContext.Session.SetString("CompraTramos", ids.Count.ToString());

            for (var t = 1; t <= ids.Count; t++)
            {
                HttpContext.Session.SetString("CompraVuelo" + t, ids[t - 1]);
            }
        }

        private List<string> VuelosSesion()
        {
            var ids = new List<string>();
            var tramos = NumeroSesion("CompraTramos");

            for (var t = 1; t <= tramos; t++)
            {
                var id = HttpContext.Session.GetString("CompraVuelo" + t);

                if (string.IsNullOrEmpty(id))
                {
                    return new List<string>();
                }

                ids.Add(id);
            }

            return ids;
        }

        private int CantidadSesion()
        {
            return NumeroSesion("CompraCantidad");
        }

        private void GuardarAsientosSesion(int[] asientos, int tramos, int cantidad)
        {
            for (var t = 1; t <= tramos; t++)
            {
                for (var p = 1; p <= cantidad; p++)
                {
                    HttpContext.Session.SetString("CompraAsiento" + t + "-" + p, asientos[(t - 1) * cantidad + (p - 1)].ToString());
                }
            }
        }

        private Dictionary<string, int> AsientosSesion()
        {
            var asientos = new Dictionary<string, int>();
            var tramos = NumeroSesion("CompraTramos");
            var cantidad = CantidadSesion();

            for (var t = 1; t <= tramos; t++)
            {
                for (var p = 1; p <= cantidad; p++)
                {
                    var numero = NumeroSesion("CompraAsiento" + t + "-" + p);

                    if (numero > 0)
                    {
                        asientos[t + "-" + p] = numero;
                    }
                }
            }

            return asientos;
        }

        private void GuardarPasajerosSesion(List<Pasajero> pasajeros)
        {
            HttpContext.Session.SetString("CompraPasajeros", pasajeros.Count.ToString());

            for (var p = 1; p <= pasajeros.Count; p++)
            {
                var pasajero = pasajeros[p - 1];
                var clave = "CompraPasajero" + p;

                HttpContext.Session.SetString(clave + "Tipo", pasajero.tipoDocumento.codigo);
                HttpContext.Session.SetString(clave + "TipoTexto", pasajero.tipoDocumento.descripcion);
                HttpContext.Session.SetString(clave + "Documento", pasajero.numeroDocumento);
                HttpContext.Session.SetString(clave + "Nombres", pasajero.nombres);
                HttpContext.Session.SetString(clave + "Apellidos", pasajero.apellidos);
                HttpContext.Session.SetString(clave + "Nacimiento", pasajero.fechaNacimiento == null ? "" : pasajero.fechaNacimiento.Value.ToString("yyyy-MM-dd"));
                HttpContext.Session.SetString(clave + "Correo", pasajero.correo ?? "");
                HttpContext.Session.SetString(clave + "Telefono", pasajero.telefono ?? "");
            }
        }

        private List<Pasajero> PasajerosSesion()
        {
            var pasajeros = new List<Pasajero>();
            var total = NumeroSesion("CompraPasajeros");

            for (var p = 1; p <= total; p++)
            {
                var clave = "CompraPasajero" + p;
                var nacimiento = HttpContext.Session.GetString(clave + "Nacimiento");
                var correo = HttpContext.Session.GetString(clave + "Correo");
                var telefono = HttpContext.Session.GetString(clave + "Telefono");

                pasajeros.Add(new Pasajero
                {
                    tipoDocumento = new TipoDocumento
                    {
                        codigo = HttpContext.Session.GetString(clave + "Tipo") ?? "",
                        descripcion = HttpContext.Session.GetString(clave + "TipoTexto") ?? ""
                    },
                    numeroDocumento = HttpContext.Session.GetString(clave + "Documento") ?? "",
                    nombres = HttpContext.Session.GetString(clave + "Nombres") ?? "",
                    apellidos = HttpContext.Session.GetString(clave + "Apellidos") ?? "",
                    fechaNacimiento = string.IsNullOrEmpty(nacimiento) ? null : DateTime.Parse(nacimiento),
                    correo = string.IsNullOrEmpty(correo) ? null : correo,
                    telefono = string.IsNullOrEmpty(telefono) ? null : telefono
                });
            }

            return pasajeros;
        }

        private Dictionary<string, string> TextoAsientos(List<Vuelo> lista, Dictionary<string, int> asientos, Dictionary<string, string> codigos, int cantidad)
        {
            var textos = new Dictionary<string, string>();

            for (var t = 1; t <= lista.Count; t++)
            {
                for (var p = 1; p <= cantidad; p++)
                {
                    var clave = t + "-" + p;

                    if (asientos.ContainsKey(clave))
                    {
                        textos[clave] = Asignacion.CodigoAsiento(codigos, lista[t - 1]._id, asientos[clave]);
                    }
                }
            }

            return textos;
        }

        private async Task PrepararSeleccionAsync(List<Vuelo> lista, int cantidad)
        {
            await LiberarReservasVencidasAsync();

            await CalcularAsientosAsync(lista);

            var codigos = await CodigosPorVueloAsync(lista);
            var nombres = new List<string>();
            var pasajeros = PasajerosSesion();

            for (var p = 1; p <= cantidad; p++)
            {
                var pasajero = pasajeros.Count >= p ? pasajeros[p - 1] : null;
                nombres.Add(pasajero != null && !string.IsNullOrEmpty(pasajero.nombres) ? pasajero.NombreCompleto : "Pasajero " + p);
            }

            ViewBag.Cantidad = cantidad;
            ViewBag.Opcion = HttpContext.Session.GetString("CompraOpcion");
            ViewBag.Seleccion = TextoAsientos(lista, AsientosSesion(), codigos, cantidad);
            ViewBag.Nombres = nombres;
        }

        private async Task PrepararPasajerosAsync(List<Vuelo> lista, Dictionary<string, int> asientos, int cantidad)
        {
            var tipos = await _context.Catalogos
                .Find(c => c.tipo == "TipoDocumentoIdentidad")
                .ToListAsync();

            var codigos = await CodigosPorVueloAsync(lista);

            ViewBag.Vuelos = lista;
            ViewBag.Cantidad = cantidad;
            ViewBag.Opcion = HttpContext.Session.GetString("CompraOpcion");
            ViewBag.Asientos = TextoAsientos(lista, asientos, codigos, cantidad);
            ViewBag.Tipos = new SelectList(tipos, "codigo", "descripcion");
        }

        private async Task PrepararConfirmacionAsync(List<Vuelo> lista, Dictionary<string, int> asientos, int cantidad)
        {
            var codigos = await CodigosPorVueloAsync(lista);

            ViewBag.Vuelos = lista;
            ViewBag.Cantidad = cantidad;
            ViewBag.Asientos = TextoAsientos(lista, asientos, codigos, cantidad);
            decimal total = 0;

            foreach (var vuelo in lista)
            {
                total += vuelo.ruta.tarifaReferencial;
            }

            ViewBag.Total = total * cantidad;
        }

        private async Task CargarGestionAsync(Reserva reservas)
        {
            var reservaId = reservas._id;
            var asignaciones = await _context.Asignaciones
                .Find(a => a.reservaId == reservaId)
                .ToListAsync();

            var vueloIds = asignaciones.Select(a => a.vueloId).Distinct().ToList();
            var listaVuelos = await _context.Vuelos
                .Find(v => vueloIds.Contains(v._id))
                .ToListAsync();
            var vuelos = listaVuelos.ToDictionary(v => v._id);

            ViewBag.Asignaciones = asignaciones
                .OrderBy(a => vuelos.ContainsKey(a.vueloId) ? vuelos[a.vueloId].Salida : DateTime.MaxValue)
                .ThenBy(a => a.numeroAsiento)
                .ToList();
            ViewBag.Vuelos = vuelos;
            ViewBag.Codigos = await CodigosPorVueloAsync(listaVuelos);
            ViewBag.Pasajeros = await DiccionarioPasajerosAsync(asignaciones.Select(a => a.pasajeroId).Distinct().ToList());
            ViewBag.Compra = await _context.Compras
                .Find(c => c.reservaId == reservaId)
                .FirstOrDefaultAsync();
            ViewBag.EsDueno = reservas.usuarioId == _userManager.GetUserId(User);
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

        private async Task CalcularAsientosAsync(List<Vuelo> vuelos)
        {
            var ids = vuelos.Select(v => v._id).ToList();
            var asignaciones = await _context.ObtenerAsignacionesQueOcupanAsync(
                Builders<Asignacion>.Filter.In(a => a.vueloId, ids));

            foreach (var vuelo in vuelos)
            {
                Aeronave? aeronave = null;
                if (vuelo.aeronave != null)
                {
                    aeronave = await _context.Aeronaves
                        .Find(a => a._id == vuelo.aeronave.aeronaveId)
                        .FirstOrDefaultAsync();
                }

                vuelo.CalcularAsientos(aeronave, asignaciones);
            }
        }

        private async Task<List<string>> IdsDeOpcionAsync(string id)
        {
            var ids = new List<string>();

            if (string.IsNullOrEmpty(id) || !ObjectId.TryParse(id, out _))
            {
                return ids;
            }

            var itinerario = await _context.Itinerarios
                .Find(i => i._id == id)
                .FirstOrDefaultAsync();

            if (itinerario == null)
            {
                ids.Add(id);
            }
            else
            {
                foreach (var tramo in itinerario.tramos.OrderBy(t => t.orden))
                {
                    ids.Add(tramo.vueloId);
                }
            }

            return ids;
        }

        private async Task<List<Vuelo>> VuelosPorIdsAsync(List<string> ids)
        {
            var lista = new List<Vuelo>();

            foreach (var id in ids)
            {
                var vuelo = await _context.Vuelos
                    .Find(v => v._id == id)
                    .FirstOrDefaultAsync();

                if (vuelo != null)
                {
                    lista.Add(vuelo);
                }
            }

            return lista;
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
