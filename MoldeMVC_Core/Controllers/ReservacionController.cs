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
            var reservas = new Reserva
            {
                opcionId = id,
                cantidadPasajeros = Reserva.CantidadPasajerosValida(pasajeros) ? pasajeros : 1
            };

            var lista = await VuelosDeLaReservaAsync(reservas);

            if (lista.Count == 0)
            {
                return NotFound();
            }

            if (lista.Any(v => !v.Comercializable))
            {
                return RedirectToAction("Buscar", "Busqueda", new { mensaje = "El vuelo seleccionado ya no está disponible para la venta." });
            }

            await PrepararSeleccionAsync(reservas, lista);
            return View(reservas);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SeleccionAsiento([Bind("opcionId,cantidadPasajeros,asientosElegidos,pasajeros")] Reserva reservas)
        {
            var lista = await VuelosDeLaReservaAsync(reservas);

            if (lista.Count == 0)
            {
                return RedirectToAction("Buscar", "Busqueda");
            }

            await LiberarReservasVencidasAsync();

            var aeronaves = await _context.Aeronaves
                .Find(Builders<Aeronave>.Filter.Empty)
                .ToListAsync();

            var asignacionesQueOcupan = await _context.ObtenerAsignacionesQueOcupanAsync(
                Builders<Asignacion>.Filter.In(a => a.vueloId, lista.Select(v => v._id)));

            var errores = reservas.ErroresAsientos(lista, aeronaves, asignacionesQueOcupan);

            foreach (var vuelo in lista)
            {
                if (!vuelo.Comercializable)
                {
                    errores.Add("El vuelo " + vuelo.CodigoTexto + " ya no está disponible para la venta.");
                }
            }

            ModelState.Clear();

            if (errores.Count > 0)
            {
                foreach (var error in errores)
                {
                    ModelState.AddModelError("", error);
                }

                await PrepararSeleccionAsync(reservas, lista);
                return View(reservas);
            }

            CompletarPasajeros(reservas);
            await PrepararPasajerosAsync(reservas, lista);
            return View("Pasajeros", reservas);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Pasajeros([Bind("opcionId,cantidadPasajeros,asientosElegidos,pasajeros")] Reserva reservas, string? accion)
        {
            ModelState.Remove("usuarioId");
            ModelState.Remove("estado");

            var lista = await VuelosDeLaReservaAsync(reservas);

            if (lista.Count == 0 || !Reserva.CantidadPasajerosValida(reservas.Cantidad) || reservas.asientosElegidos.Count != lista.Count * reservas.Cantidad)
            {
                return RedirectToAction("Buscar", "Busqueda");
            }

            if (accion == "asientos")
            {
                ModelState.Clear();
                await PrepararSeleccionAsync(reservas, lista);
                return View("SeleccionAsiento", reservas);
            }

            await ValidarPasajerosAsync(reservas);

            if (!ModelState.IsValid)
            {
                await PrepararPasajerosAsync(reservas, lista);
                return View(reservas);
            }

            ModelState.Clear();
            await PrepararConfirmacionAsync(reservas, lista);
            return View("Confirmar", reservas);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Confirmar([Bind("opcionId,cantidadPasajeros,asientosElegidos,pasajeros,aceptaCondiciones")] Reserva reservas, string? accion)
        {
            ModelState.Remove("usuarioId");
            ModelState.Remove("estado");

            var lista = await VuelosDeLaReservaAsync(reservas);

            if (lista.Count == 0 || !Reserva.CantidadPasajerosValida(reservas.Cantidad))
            {
                return RedirectToAction("Buscar", "Busqueda");
            }

            if (accion == "modificar")
            {
                ModelState.Clear();
                await PrepararPasajerosAsync(reservas, lista);
                return View("Pasajeros", reservas);
            }

            var usuarioId = _userManager.GetUserId(User);

            if (string.IsNullOrEmpty(usuarioId))
            {
                return Challenge();
            }

            if (!reservas.aceptaCondiciones)
            {
                ModelState.AddModelError("aceptaCondiciones", "Debes aceptar las condiciones de la reserva.");
            }

            await LiberarReservasVencidasAsync();
            await ValidarPasajerosAsync(reservas);

            var ids = lista.Select(v => v._id).ToList();
            var codigos = await CodigosPorVueloAsync(lista);
            var aeronaves = await _context.Aeronaves
                .Find(Builders<Aeronave>.Filter.Empty)
                .ToListAsync();

            var asignacionesQueOcupan = await _context.ObtenerAsignacionesQueOcupanAsync(
                Builders<Asignacion>.Filter.In(a => a.vueloId, ids));

            var errores = reservas.ErroresAsientos(lista, aeronaves, asignacionesQueOcupan);

            Vuelo.CalcularOcupacion(lista, asignacionesQueOcupan);

            foreach (var vuelo in lista)
            {
                if (!vuelo.Comercializable)
                {
                    errores.Add("El vuelo " + vuelo.CodigoTexto + " ya no está disponible para la venta.");
                }
                else if (!vuelo.PuedeRegistrarOcupacion(reservas.Cantidad))
                {
                    errores.Add("El vuelo " + vuelo.CodigoTexto + " no tiene asientos suficientes: la capacidad máxima es de " + Vuelo.CapacidadMaxima + " asientos.");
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
                var reservaActiva = reservasUsuario.First(r => r._id == asignacion.reservaId);
                var vuelo = lista.First(v => v._id == asignacion.vueloId);
                errores.Add("Ya tienes la reserva activa " + reservaActiva.codigoReserva + " para el vuelo " + vuelo.CodigoTexto + ".");
            }

            var existentes = new List<Pasajero?>();

            foreach (var pasajero in reservas.pasajeros)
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
                await PrepararConfirmacionAsync(reservas, lista);
                return View(reservas);
            }

            try
            {
                var ultimoPasajero = await _context.Pasajeros
                    .Find(Builders<Pasajero>.Filter.Empty)
                    .SortByDescending(p => p.idSql)
                    .FirstOrDefaultAsync();

                var siguientePasajero = ultimoPasajero == null ? 1 : ultimoPasajero.idSql + 1;
                var pasajeroIds = new List<string>();
                var posicionPasajero = 0;

                foreach (var pasajero in reservas.pasajeros)
                {
                    var existente = existentes[posicionPasajero];

                    if (existente != null)
                    {
                        pasajeroIds.Add(existente._id);
                    }
                    else
                    {
                        pasajero._id = ObjectId.GenerateNewId().ToString();
                        pasajero.idSql = siguientePasajero;
                        pasajero.fechaRegistro = DateTime.Now;
                        siguientePasajero++;

                        await _context.Pasajeros.InsertOneAsync(pasajero);
                        pasajeroIds.Add(pasajero._id);
                    }

                    posicionPasajero++;
                }

                var ultimaReserva = await _context.Reservas
                    .Find(Builders<Reserva>.Filter.Empty)
                    .SortByDescending(r => r.idSql)
                    .FirstOrDefaultAsync();

                var nueva = new Reserva
                {
                    _id = ObjectId.GenerateNewId().ToString(),
                    idSql = ultimaReserva == null ? 1 : ultimaReserva.idSql + 1,
                    usuarioId = usuarioId,
                    fechaCreacion = DateTime.Now,
                    fechaExpiracion = DateTime.Now.AddMinutes(Reserva.MinutosReservaPendiente),
                    estado = "PENDIENTE",
                    motivoCancelacion = null
                };

                nueva.codigoReserva = "RV" + nueva.idSql.ToString("D8");

                await _context.Reservas.InsertOneAsync(nueva);

                var ultimaAsignacion = await _context.Asignaciones
                    .Find(Builders<Asignacion>.Filter.Empty)
                    .SortByDescending(a => a.idSql)
                    .FirstOrDefaultAsync();

                var siguienteAsignacion = ultimaAsignacion == null ? 1 : ultimaAsignacion.idSql + 1;
                var nuevasAsignaciones = new List<Asignacion>();
                var posicionAsiento = 0;

                foreach (var numeroAsiento in reservas.asientosElegidos)
                {
                    var vuelo = lista[posicionAsiento / reservas.Cantidad];

                    var asignaciones = new Asignacion
                    {
                        _id = ObjectId.GenerateNewId().ToString(),
                        idSql = siguienteAsignacion,
                        reservaId = nueva._id,
                        pasajeroId = pasajeroIds[posicionAsiento % reservas.Cantidad],
                        vueloId = vuelo._id,
                        numeroAsiento = numeroAsiento,
                        importeTramo = vuelo.ruta.tarifaReferencial,
                        estado = "PENDIENTE",
                        fechaAsignacion = DateTime.Now,
                        checkIn = null
                    };

                    await _context.Asignaciones.InsertOneAsync(asignaciones);
                    nuevasAsignaciones.Add(asignaciones);
                    siguienteAsignacion++;
                    posicionAsiento++;
                }

                var tomados = new List<string>();

                foreach (var asignacion in nuevasAsignaciones)
                {
                    var vueloId = asignacion.vueloId;
                    var numero = asignacion.numeroAsiento;

                    var mismoAsiento = await _context.ObtenerAsignacionesQueOcupanAsync(
                        Builders<Asignacion>.Filter.And(
                            Builders<Asignacion>.Filter.Eq(a => a.vueloId, vueloId),
                            Builders<Asignacion>.Filter.Eq(a => a.numeroAsiento, numero)));

                    if (!asignacion.GanaElAsiento(mismoAsiento))
                    {
                        var vuelo = lista.First(v => v._id == vueloId);
                        tomados.Add(Asignacion.CodigoAsiento(codigos, vueloId, numero) + " del vuelo " + vuelo.CodigoTexto);
                    }
                }

                if (tomados.Count > 0)
                {
                    foreach (var asignacion in nuevasAsignaciones)
                    {
                        var asignacionId = asignacion._id;
                        await _context.Asignaciones.DeleteOneAsync(a => a._id == asignacionId);
                    }

                    var nuevaId = nueva._id;
                    await _context.Reservas.DeleteOneAsync(r => r._id == nuevaId);

                    ModelState.Clear();
                    ModelState.AddModelError("", "El asiento " + string.Join(", ", tomados) + " acaba de ser tomado por otra reserva. Elige otro asiento.");
                    await PrepararSeleccionAsync(reservas, lista);
                    return View("SeleccionAsiento", reservas);
                }

                if (accion == "pagar")
                {
                    return RedirectToAction("Pagar", "Compra", new { id = nueva._id });
                }

                return RedirectToAction("Confirmacion", "Compra", new { id = nueva._id });
            }
            catch (MongoWriteException ex)
            {
                _logger.LogError(ex, "Error de base de datos al registrar la reserva.");
                ModelState.AddModelError("", "No se pudo registrar la reserva. Verifique los datos ingresados.");
                await PrepararConfirmacionAsync(reservas, lista);
                return View(reservas);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error inesperado al registrar la reserva.");
                ModelState.AddModelError("", "Ocurrió un error inesperado al registrar la reserva.");
                await PrepararConfirmacionAsync(reservas, lista);
                return View(reservas);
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

            var vuelos = await DiccionarioVuelosAsync(asignaciones.Select(a => a.vueloId).Distinct().ToList());

            foreach (var reserva in reservas)
            {
                reserva.CalcularDetalle(asignaciones, vuelos);
            }

            var comprasPorReserva = new Dictionary<string, Compra>();
            var comprobantesPorReserva = new Dictionary<string, string>();

            foreach (var compra in compras)
            {
                if (!comprasPorReserva.ContainsKey(compra.reservaId))
                {
                    comprasPorReserva[compra.reservaId] = compra;

                    var comprobante = compra.comprobantes.FirstOrDefault(c => c.estado == "EMITIDO");

                    if (comprobante != null)
                    {
                        comprobantesPorReserva[compra.reservaId] = comprobante.numero;
                    }
                }
            }

            ViewBag.Compras = comprasPorReserva;
            ViewBag.Comprobantes = comprobantesPorReserva;
            ViewBag.Pendientes = reservas.Where(r => r.estado == "PENDIENTE" && r.fechaExpiracion != null).ToList();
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
        public async Task<IActionResult> Cancelar(string id, [Bind("motivoCancelacion")] Reserva form)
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

            ModelState.Remove("usuarioId");
            ModelState.Remove("estado");

            reservas.motivoCancelacion = (form.motivoCancelacion ?? "").Trim();

            if (ModelState.IsValid && !reservas.MotivoCancelacionValido())
            {
                ModelState.AddModelError("motivoCancelacion", "El motivo debe tener entre 10 y 300 caracteres.");
            }

            var asignaciones = await _context.Asignaciones
                .Find(a => a.reservaId == id)
                .ToListAsync();

            var vuelos = await DiccionarioVuelosAsync(asignaciones.Select(a => a.vueloId).Distinct().ToList());

            foreach (var error in reservas.ErroresCancelacion(asignaciones, vuelos, DateTime.Now))
            {
                ModelState.AddModelError("", error);
            }

            if (!ModelState.IsValid)
            {
                await CargarGestionAsync(reservas);
                return View("Gestionar", reservas);
            }

            try
            {
                reservas.CambiarEstado("CANCELADA");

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

        private async Task ValidarPasajerosAsync(Reserva reservas)
        {
            var tipos = await _context.Catalogos
                .Find(c => c.tipo == "TipoDocumentoIdentidad")
                .ToListAsync();

            if (reservas.pasajeros.Count != reservas.Cantidad)
            {
                ModelState.AddModelError("", "Complete los datos de todos los pasajeros.");
            }

            foreach (var pasajero in reservas.pasajeros)
            {
                if (pasajero.tipoDocumento == null)
                {
                    pasajero.tipoDocumento = new TipoDocumento { codigo = "", descripcion = "" };
                }

                pasajero.numeroDocumento = (pasajero.numeroDocumento ?? "").Trim().ToUpper();
                pasajero.nombres = (pasajero.nombres ?? "").Trim();
                pasajero.apellidos = (pasajero.apellidos ?? "").Trim();
            }

            var posicion = 0;

            foreach (var pasajero in reservas.pasajeros)
            {
                var prefijo = "pasajeros[" + posicion + "].";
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

                if (codigo == "CEDULA" && numero != "" && !pasajero.CedulaValida(numero))
                {
                    ModelState.AddModelError(prefijo + "numeroDocumento", "Cédula inválida " + numero);
                }

                if (numero != "" && reservas.DocumentoRepetido(pasajero))
                {
                    ModelState.AddModelError(prefijo + "numeroDocumento", "Este documento ya está registrado para otro pasajero de esta reserva.");
                }

                if (!pasajero.FechaNacimientoValida())
                {
                    ModelState.AddModelError(prefijo + "fechaNacimiento", "La fecha debe ser posterior a 01/01/1900 y no puede ser futura.");
                }

                posicion++;
            }
        }

        private void CompletarPasajeros(Reserva reservas)
        {
            var lista = new List<Pasajero>();
            var posicion = 0;

            foreach (var numero in reservas.asientosElegidos.Take(reservas.Cantidad))
            {
                if (posicion < reservas.pasajeros.Count)
                {
                    lista.Add(reservas.pasajeros[posicion]);
                }
                else
                {
                    lista.Add(new Pasajero { tipoDocumento = new TipoDocumento { codigo = "CEDULA", descripcion = "Cédula de identidad" } });
                }

                posicion++;
            }

            reservas.pasajeros = lista;
        }

        private Dictionary<string, string> TextoAsientos(Reserva reservas, List<Vuelo> lista, Dictionary<string, string> codigos)
        {
            var textos = new Dictionary<string, string>();

            if (reservas.Cantidad < 1)
            {
                return textos;
            }

            var posicion = 0;

            foreach (var numero in reservas.asientosElegidos)
            {
                var tramo = posicion / reservas.Cantidad + 1;
                var pasajero = posicion % reservas.Cantidad + 1;

                if (tramo <= lista.Count)
                {
                    textos[tramo + "-" + pasajero] = Asignacion.CodigoAsiento(codigos, lista[tramo - 1]._id, numero);
                }

                posicion++;
            }

            return textos;
        }

        private async Task PrepararSeleccionAsync(Reserva reservas, List<Vuelo> lista)
        {
            await LiberarReservasVencidasAsync();

            await CalcularAsientosAsync(lista);

            var codigos = await CodigosPorVueloAsync(lista);

            ViewBag.Vuelos = lista;
            ViewBag.Seleccion = TextoAsientos(reservas, lista, codigos);
            ViewBag.Nombres = reservas.NombresPasajeros();
            ViewBag.Faltantes = reservas.VuelosSinCupo(lista);
        }

        private async Task PrepararPasajerosAsync(Reserva reservas, List<Vuelo> lista)
        {
            var tipos = await _context.Catalogos
                .Find(c => c.tipo == "TipoDocumentoIdentidad")
                .ToListAsync();

            var codigos = await CodigosPorVueloAsync(lista);

            ViewBag.Vuelos = lista;
            ViewBag.Asientos = TextoAsientos(reservas, lista, codigos);
            ViewBag.Tipos = new SelectList(tipos, "codigo", "descripcion");
        }

        private async Task PrepararConfirmacionAsync(Reserva reservas, List<Vuelo> lista)
        {
            var codigos = await CodigosPorVueloAsync(lista);

            ViewBag.Vuelos = lista;
            ViewBag.Asientos = TextoAsientos(reservas, lista, codigos);
            ViewBag.Total = Reserva.Total(lista, reservas.Cantidad);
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

            var ordenadas = asignaciones
                .OrderBy(a => vuelos.ContainsKey(a.vueloId) ? vuelos[a.vueloId].Salida : DateTime.MaxValue)
                .ThenBy(a => a.numeroAsiento)
                .ToList();

            var codigos = await CodigosPorVueloAsync(listaVuelos);

            ViewBag.Asignaciones = ordenadas;
            ViewBag.Vuelos = vuelos;
            ViewBag.Codigos = codigos;
            ViewBag.Pasajeros = await DiccionarioPasajerosAsync(asignaciones.Select(a => a.pasajeroId).Distinct().ToList());
            ViewBag.Compra = await _context.Compras
                .Find(c => c.reservaId == reservaId)
                .FirstOrDefaultAsync();
            ViewBag.TramoPorVuelo = Asignacion.NumerarTramos(ordenadas);
            ViewBag.AsientosLiberados = string.Join(", ", ordenadas
                .Where(a => a.estado == "PENDIENTE" || a.estado == "CONFIRMADA")
                .Select(a => Asignacion.CodigoAsiento(codigos, a.vueloId, a.numeroAsiento))
                .Distinct());
            ViewBag.ConCheckIn = asignaciones.Any(a => a.CheckInCompletado);

            var esDueno = reservas.usuarioId == _userManager.GetUserId(User);
            ViewBag.EsDueno = esDueno;
            ViewBag.Cancelable = esDueno && reservas.ErroresCancelacion(asignaciones, vuelos, DateTime.Now).Count == 0;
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

        private async Task<List<Vuelo>> VuelosDeLaReservaAsync(Reserva reservas)
        {
            var ids = await IdsDeOpcionAsync(reservas.opcionId ?? "");
            var lista = await VuelosPorIdsAsync(ids);

            if (ids.Count == 0 || lista.Count != ids.Count)
            {
                return new List<Vuelo>();
            }

            return lista;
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
