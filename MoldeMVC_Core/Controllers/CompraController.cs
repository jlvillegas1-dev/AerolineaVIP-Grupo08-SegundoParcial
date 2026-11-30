using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using MongoDB.Bson;
using MongoDB.Driver;
using MoldeMVC_Core.Data;
using MoldeMVC_Core.Models;

namespace MoldeMVC_Core.Controllers
{
    [Authorize(Roles = "Superusuario,Administrador,Counter,Cliente")]
    public class CompraController : Controller
    {
        private readonly AerolineaMongoContext _context;
        private readonly UserManager<IdentityUser> _userManager;
        private readonly ILogger<CompraController> _logger;

        public CompraController(AerolineaMongoContext context, UserManager<IdentityUser> userManager, ILogger<CompraController> logger)
        {
            _context = context;
            _userManager = userManager;
            _logger = logger;
        }

        public async Task<IActionResult> Pagar(string id)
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

            if (reservas.estado == "CONFIRMADA")
            {
                return RedirectToAction(nameof(Confirmacion), new { id });
            }

            var compra = await _context.Compras
                .Find(c => c.reservaId == id)
                .FirstOrDefaultAsync();

            await CargarPagoAsync(reservas);
            ViewBag.Clave = compra == null ? ObjectId.GenerateNewId().ToString() : compra.claveIdempotencia;
            return View(reservas);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Pagar(string id, string? claveIdempotencia, string? metodoPago, string? marcaTarjeta, string? numeroTarjeta, string? nombreTitular, string? vencimiento, string? codigoSeguridad)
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

            var compra = await _context.Compras
                .Find(c => c.reservaId == id)
                .FirstOrDefaultAsync();

            if (reservas.estado == "CONFIRMADA" || (compra != null && compra.estado == "PAGADA"))
            {
                return RedirectToAction(nameof(Confirmacion), new { id });
            }

            if (reservas.estado != "PENDIENTE")
            {
                ModelState.AddModelError("", "La reserva " + reservas.codigoReserva + " ya no admite pagos porque está " + reservas.estado.ToLower() + ".");
            }

            var metodo = await _context.Catalogos
                .Find(c => c.tipo == "MetodoPago" && c.codigo == metodoPago && c.activo == true)
                .FirstOrDefaultAsync();

            var marca = await _context.Catalogos
                .Find(c => c.tipo == "MarcaTarjeta" && c.codigo == marcaTarjeta && c.activa == true)
                .FirstOrDefaultAsync();

            var numero = (numeroTarjeta ?? "").Replace(" ", "");
            var titular = (nombreTitular ?? "").Trim();
            var codigo = codigoSeguridad ?? "";

            if (metodo == null)
            {
                ModelState.AddModelError("metodoPago", "Elige el tipo de tarjeta.");
            }

            if (marca == null)
            {
                ModelState.AddModelError("marcaTarjeta", "Elige la marca de la tarjeta.");
            }
            else
            {
                if (numero.Length != marca.longitudNumero || !SoloDigitos(numero))
                {
                    ModelState.AddModelError("numeroTarjeta", "El número debe tener " + marca.longitudNumero + " dígitos para " + marca.descripcion + ".");
                }

                if (codigo.Length != marca.longitudCodigoSeguridad || !SoloDigitos(codigo))
                {
                    ModelState.AddModelError("codigoSeguridad", "El código debe tener " + marca.longitudCodigoSeguridad + " dígitos.");
                }
            }

            var letras = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyzÁÉÍÓÚáéíóúÑñÜü ";
            var titularValido = titular.Length >= 2 && titular.Length <= 100;

            foreach (var caracter in titular)
            {
                if (!letras.Contains(caracter))
                {
                    titularValido = false;
                }
            }

            if (!titularValido)
            {
                ModelState.AddModelError("nombreTitular", "Usa solo letras y espacios (mínimo 2).");
            }

            var textoVencimiento = (vencimiento ?? "").Trim();

            if (textoVencimiento.Length != 5 || textoVencimiento.Substring(2, 1) != "/"
                || !SoloDigitos(textoVencimiento.Substring(0, 2)) || !SoloDigitos(textoVencimiento.Substring(3, 2)))
            {
                ModelState.AddModelError("vencimiento", "Usa el formato MM/AA.");
            }
            else
            {
                var mes = int.Parse(textoVencimiento.Substring(0, 2));
                var anio = 2000 + int.Parse(textoVencimiento.Substring(3, 2));

                if (mes < 1 || mes > 12)
                {
                    ModelState.AddModelError("vencimiento", "El mes debe estar entre 01 y 12.");
                }
                else if (anio < DateTime.Today.Year || (anio == DateTime.Today.Year && mes < DateTime.Today.Month))
                {
                    ModelState.AddModelError("vencimiento", "La tarjeta está vencida.");
                }
            }

            if (!ModelState.IsValid || metodo == null || marca == null)
            {
                await CargarPagoAsync(reservas);
                ViewBag.Clave = claveIdempotencia;
                return View(reservas);
            }

            try
            {
                var asignaciones = await _context.Asignaciones
                    .Find(a => a.reservaId == id && a.estado == "PENDIENTE")
                    .ToListAsync();

                decimal importe = 0;

                foreach (var asignacion in asignaciones)
                {
                    importe += asignacion.importeTramo;
                }

                var nueva = compra == null;

                if (compra == null)
                {
                    var clave = string.IsNullOrEmpty(claveIdempotencia) ? ObjectId.GenerateNewId().ToString() : claveIdempotencia;

                    var claveUsada = await _context.Compras
                        .Find(c => c.claveIdempotencia == clave)
                        .AnyAsync();

                    if (claveUsada)
                    {
                        return RedirectToAction(nameof(Confirmacion), new { id });
                    }

                    var ultima = await _context.Compras
                        .Find(Builders<Compra>.Filter.Empty)
                        .SortByDescending(c => c.idSql)
                        .FirstOrDefaultAsync();

                    compra = new Compra
                    {
                        _id = ObjectId.GenerateNewId().ToString(),
                        idSql = ultima == null ? 1 : ultima.idSql + 1,
                        reservaId = id,
                        fechaCompra = DateTime.Now,
                        importe = importe,
                        moneda = "USD",
                        estado = "PENDIENTE",
                        claveIdempotencia = clave,
                        pagos = new List<PagoCompra>(),
                        comprobantes = new List<ComprobanteCompra>()
                    };
                }

                var todas = await _context.Compras
                    .Find(Builders<Compra>.Filter.Empty)
                    .ToListAsync();

                var siguientePago = 1;
                var siguienteComprobante = 1;
                var confirmaciones = 0;
                var facturas = 0;

                foreach (var otra in todas)
                {
                    foreach (var pago in otra.pagos)
                    {
                        if (pago.idSql >= siguientePago)
                        {
                            siguientePago = pago.idSql + 1;
                        }
                    }

                    foreach (var comprobante in otra.comprobantes)
                    {
                        if (comprobante.idSql >= siguienteComprobante)
                        {
                            siguienteComprobante = comprobante.idSql + 1;
                        }

                        if (comprobante.tipo == "CONFIRMACION")
                        {
                            confirmaciones++;
                        }

                        if (comprobante.tipo == "FACTURA")
                        {
                            facturas++;
                        }
                    }
                }

                var ultimosDigitos = numero.Substring(numero.Length - 4);
                var aprobado = ultimosDigitos != "0000";

                compra.pagos.Add(new PagoCompra
                {
                    idSql = siguientePago,
                    fechaPago = DateTime.Now,
                    importe = importe,
                    estado = aprobado ? "APROBADO" : "RECHAZADO",
                    metodoPago = metodo.codigo,
                    marcaTarjeta = marca.codigo,
                    ultimosCuatroDigitos = ultimosDigitos,
                    nombreTitular = titular.ToUpper(),
                    codigoOperacion = "OP-" + reservas.codigoReserva + "-" + (compra.pagos.Count + 1).ToString("D2"),
                    esSimulado = true,
                    mensajeResultado = aprobado ? "Pago aprobado." : "Pago rechazado: la tarjeta no fue aprobada."
                });

                if (aprobado)
                {
                    compra.estado = "PAGADA";
                    compra.importe = importe;
                    compra.comprobantes.Add(new ComprobanteCompra
                    {
                        idSql = siguienteComprobante,
                        tipo = "CONFIRMACION",
                        numero = "CNF-" + (confirmaciones + 1).ToString("D6"),
                        fechaEmision = DateTime.Now,
                        estado = "EMITIDO"
                    });
                    compra.comprobantes.Add(new ComprobanteCompra
                    {
                        idSql = siguienteComprobante + 1,
                        tipo = "FACTURA",
                        numero = "FAC-" + (facturas + 1).ToString("D6"),
                        fechaEmision = DateTime.Now,
                        estado = "EMITIDO"
                    });

                    reservas.estado = "CONFIRMADA";
                    reservas.fechaExpiracion = null;
                    await _context.Reservas.ReplaceOneAsync(r => r._id == id, reservas);

                    foreach (var asignacion in asignaciones)
                    {
                        var asignacionId = asignacion._id;
                        asignacion.estado = "CONFIRMADA";
                        await _context.Asignaciones.ReplaceOneAsync(a => a._id == asignacionId, asignacion);
                    }
                }

                if (nueva)
                {
                    await _context.Compras.InsertOneAsync(compra);
                }
                else
                {
                    var compraId = compra._id;
                    await _context.Compras.ReplaceOneAsync(c => c._id == compraId, compra);
                }

                return RedirectToAction(nameof(Confirmacion), new { id });
            }
            catch (MongoWriteException ex)
            {
                _logger.LogError(ex, "Error de base de datos al registrar el pago de la reserva {ReservaId}.", id);
                ModelState.AddModelError("", "No se pudo registrar el pago. Intente nuevamente.");
                await CargarPagoAsync(reservas);
                ViewBag.Clave = claveIdempotencia;
                return View(reservas);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error inesperado al registrar el pago de la reserva {ReservaId}.", id);
                ModelState.AddModelError("", "Ocurrió un error inesperado al registrar el pago.");
                await CargarPagoAsync(reservas);
                ViewBag.Clave = claveIdempotencia;
                return View(reservas);
            }
        }

        public async Task<IActionResult> Confirmacion(string id)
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

            await CargarPagoAsync(reservas);
            return View(reservas);
        }

        private async Task CargarPagoAsync(Reserva reservas)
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
            ViewBag.Metodos = await _context.Catalogos
                .Find(c => c.tipo == "MetodoPago" && c.activo == true)
                .ToListAsync();
            ViewBag.Marcas = await _context.Catalogos
                .Find(c => c.tipo == "MarcaTarjeta" && c.activa == true)
                .ToListAsync();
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

        private bool SoloDigitos(string texto)
        {
            foreach (var caracter in texto)
            {
                if (caracter < '0' || caracter > '9')
                {
                    return false;
                }
            }

            return true;
        }

        private bool PuedeVerTodo()
        {
            return User.IsInRole("Superusuario") || User.IsInRole("Administrador") || User.IsInRole("Counter");
        }
    }
}
