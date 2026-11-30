using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using MongoDB.Bson;
using MongoDB.Driver;
using MoldeMVC_Core.Data;
using MoldeMVC_Core.Models;
using Microsoft.AspNetCore.Authorization;
using MoldeMVC_Core.Filters;

namespace MoldeMVC_Core.Controllers
{
    [Authorize]
    public class VueloController : Controller
    {
        private readonly AerolineaMongoContext _context;
        private readonly ILogger<VueloController> _logger;
        private static readonly string[] Dias = { "", "Lunes", "Martes", "Miércoles", "Jueves", "Viernes", "Sábado", "Domingo" };

        public VueloController(AerolineaMongoContext context, ILogger<VueloController> logger)
        {
            _context = context;
            _logger = logger;
        }

        // ======================= LISTAR Y DETALLE =======================

        // GET: Vuelo
        [AutorizarPermiso("Vuelos", "Ver")]
        public async Task<IActionResult> Index()
        {
            try
            {
                var vuelos = await _context.Vuelos
                    .Find(Builders<Vuelo>.Filter.Empty)
                    .SortBy(v => v.fechaOperacion)
                    .ToListAsync();

                var asignaciones = await _context.ObtenerAsignacionesQueOcupanAsync(Builders<Asignacion>.Filter.Empty);
                Vuelo.CalcularOcupacion(vuelos, asignaciones);

                return View(vuelos);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al cargar el listado de vuelos.");
                TempData["Error"] = "No se pudo cargar el listado de vuelos.";
                return View(new List<Vuelo>());
            }
        }

        // GET: Vuelo/Details/5
        [AutorizarPermiso("Vuelos", "Ver")]
        public async Task<IActionResult> Details(string id)
        {
            if (string.IsNullOrEmpty(id) || !ObjectId.TryParse(id, out _))
            {
                return NotFound();
            }

            try
            {
                var vuelo = await _context.Vuelos
                    .Find(v => v._id == id)
                    .FirstOrDefaultAsync();

                if (vuelo == null)
                {
                    return NotFound();
                }

                var asignaciones = await _context.ObtenerAsignacionesQueOcupanAsync(
                    Builders<Asignacion>.Filter.Eq(a => a.vueloId, id));

                Aeronave? aeronave = null;
                if (vuelo.aeronave != null)
                {
                    aeronave = await _context.Aeronaves
                        .Find(a => a._id == vuelo.aeronave.aeronaveId)
                        .FirstOrDefaultAsync();
                }

                vuelo.CalcularAsientos(aeronave, asignaciones);

                return View(vuelo);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al obtener detalles del vuelo {VueloId}.", id);
                TempData["Error"] = "No se pudieron cargar los detalles del vuelo.";
                return RedirectToAction(nameof(Index));
            }
        }

        // ======================= CREAR =======================

        // GET: Vuelo/Create
        [AutorizarPermiso("Vuelos", "Crear")]
        public async Task<IActionResult> Create()
        {
            try
            {
                var form = new Vuelo { fechaOperacion = DateTime.Today, estado = "PROGRAMADO" };
                await CargarListasAsync(form);
                return View(form);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al cargar el formulario de creación de vuelo.");
                TempData["Error"] = "No se pudo cargar el formulario de creación de vuelo.";
                return RedirectToAction(nameof(Index));
            }
        }

        // POST: Vuelo/Create
        // To protect from overposting attacks, enable the specific properties you want to bind to.
        // For more details, see http://go.microsoft.com/fwlink/?LinkId=317598.
        [HttpPost]
        [ValidateAntiForgeryToken]
        [AutorizarPermiso("Vuelos", "Crear")]
        public async Task<IActionResult> Create([Bind("frecuenciaIdSql,fechaOperacion,aeronaveId,estado")] Vuelo form)
        {
            Vuelo? vuelo = null;
            if (ModelState.IsValid)
            {
                vuelo = await ArmarVueloAsync(form, null);
            }

            if (!ModelState.IsValid || vuelo == null)
            {
                await CargarListasAsync(form);
                return View(form);
            }

            try
            {
                // idSql es obligatorio en el $jsonSchema y unico por indice: siguiente = maximo + 1
                var ultimo = await _context.Vuelos
                    .Find(Builders<Vuelo>.Filter.Empty)
                    .SortByDescending(v => v.idSql)
                    .FirstOrDefaultAsync();
                vuelo.idSql = (ultimo?.idSql ?? 0) + 1;

                await _context.Vuelos.InsertOneAsync(vuelo);
                return RedirectToAction(nameof(Index));
            }
            catch (MongoWriteException ex)
            {
                _logger.LogError(ex, "Error de base de datos al crear el vuelo.");
                ModelState.AddModelError("", MensajeMongo(ex));
                await CargarListasAsync(form);
                return View(form);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error inesperado al crear el vuelo.");
                ModelState.AddModelError("", "Ocurrió un error inesperado al guardar el vuelo.");
                await CargarListasAsync(form);
                return View(form);
            }
        }

        // ======================= EDITAR =======================

        // GET: Vuelo/Edit/5
        [AutorizarPermiso("Vuelos", "Actualizar")]
        public async Task<IActionResult> Edit(string id)
        {
            if (string.IsNullOrEmpty(id) || !ObjectId.TryParse(id, out _))
            {
                return NotFound();
            }

            try
            {
                var vuelo = await _context.Vuelos.Find(v => v._id == id).FirstOrDefaultAsync();
                if (vuelo == null)
                {
                    return NotFound();
                }

                // Se llenan los campos del formulario con lo que ya tiene el vuelo
                vuelo.frecuenciaIdSql = vuelo.frecuencia.idSql;
                vuelo.aeronaveId = vuelo.aeronave?.aeronaveId;
                vuelo.fechaOperacion = vuelo.fechaOperacion.Date;

                await CargarListasAsync(vuelo);
                return View(vuelo);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al cargar el vuelo {VueloId} para edición.", id);
                TempData["Error"] = "No se pudo cargar el vuelo seleccionado.";
                return RedirectToAction(nameof(Index));
            }
        }

        // POST: Vuelo/Edit/5
        // To protect from overposting attacks, enable the specific properties you want to bind to.
        // For more details, see http://go.microsoft.com/fwlink/?LinkId=317598.
        [HttpPost]
        [ValidateAntiForgeryToken]
        [AutorizarPermiso("Vuelos", "Actualizar")]
        public async Task<IActionResult> Edit(string id, [Bind("_id,frecuenciaIdSql,fechaOperacion,aeronaveId,estado")] Vuelo form)
        {
            if (string.IsNullOrEmpty(id) || !ObjectId.TryParse(id, out _) || id != form._id)
            {
                return NotFound();
            }

            var original = await _context.Vuelos.Find(v => v._id == id).FirstOrDefaultAsync();
            if (original == null)
            {
                return NotFound();
            }

            Vuelo? vuelo = null;
            if (ModelState.IsValid)
            {
                vuelo = await ArmarVueloAsync(form, original);
            }

            if (!ModelState.IsValid || vuelo == null)
            {
                await CargarListasAsync(form);
                return View(form);
            }

            try
            {
                var resultado = await _context.Vuelos.ReplaceOneAsync(v => v._id == id, vuelo);
                if (resultado.MatchedCount == 0)
                {
                    return NotFound();
                }
                return RedirectToAction(nameof(Index));
            }
            catch (MongoWriteException ex)
            {
                _logger.LogError(ex, "Error de base de datos al actualizar el vuelo {VueloId}.", id);
                ModelState.AddModelError("", MensajeMongo(ex));
                await CargarListasAsync(form);
                return View(form);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error inesperado al actualizar el vuelo {VueloId}.", id);
                ModelState.AddModelError("", "Ocurrió un error inesperado al actualizar el vuelo.");
                await CargarListasAsync(form);
                return View(form);
            }
        }

        // ======================= ELIMINAR =======================

        // GET: Vuelo/Delete/5
        [AutorizarPermiso("Vuelos", "Eliminar")]
        public async Task<IActionResult> Delete(string id)
        {
            if (string.IsNullOrEmpty(id) || !ObjectId.TryParse(id, out _))
            {
                return NotFound();
            }

            try
            {
                var vuelo = await _context.Vuelos.Find(v => v._id == id).FirstOrDefaultAsync();
                if (vuelo == null)
                {
                    return NotFound();
                }

                return View(vuelo);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al cargar el vuelo {VueloId} para eliminación.", id);
                TempData["Error"] = "No se pudo cargar el vuelo seleccionado.";
                return RedirectToAction(nameof(Index));
            }
        }

        // POST: Vuelo/Delete/5
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        [AutorizarPermiso("Vuelos", "Eliminar")]
        public async Task<IActionResult> DeleteConfirmed(string id)
        {
            if (string.IsNullOrEmpty(id) || !ObjectId.TryParse(id, out _))
            {
                return NotFound();
            }

            try
            {
                var vuelo = await _context.Vuelos.Find(v => v._id == id).FirstOrDefaultAsync();
                if (vuelo == null)
                {
                    return NotFound();
                }

                // Mongo no tiene claves foraneas: revisamos las referencias a mano
                var tieneAsignaciones = await TieneAsignacionesAsync(id);
                var enItinerario = await _context.Itinerarios
                    .Find(Builders<Itinerario>.Filter.ElemMatch(i => i.tramos, t => t.vueloId == id))
                    .AnyAsync();

                if (tieneAsignaciones || enItinerario)
                {
                    ModelState.AddModelError("", "No se puede eliminar: el vuelo tiene asientos asignados o forma parte de un itinerario.");
                    return View("Delete", vuelo);
                }

                await _context.Vuelos.DeleteOneAsync(v => v._id == id);
            }
            catch (MongoWriteException ex)
            {
                _logger.LogError(ex, "Error de base de datos al eliminar el vuelo {VueloId}.", id);
                TempData["Error"] = "No se pudo eliminar el vuelo. Verifique que no tenga registros asociados.";
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error inesperado al eliminar el vuelo {VueloId}.", id);
                TempData["Error"] = "Ocurrió un error inesperado al eliminar el vuelo.";
            }

            return RedirectToAction(nameof(Index));
        }

        // ======================= METODOS DE APOYO =======================

        // Llena las listas desplegables: frecuencias (de rutas), aeronaves y estados (de catalogos)
        private async Task CargarListasAsync(Vuelo form)
        {
            var rutas = await _context.Rutas.Find(Builders<Ruta>.Filter.Empty).ToListAsync();
            var frecuencias = rutas
                .SelectMany(r => r.frecuencias.Select(f => new { r, f }))
                .OrderBy(x => x.f.diaSemana).ThenBy(x => x.f.horaSalida)
                .Select(x => new
                {
                    Id = x.f.idSql,
                    Texto = x.r.origen.codigoIATA + " → " + x.r.destino.codigoIATA + " · " + Dias[x.f.diaSemana]
                            + " · " + Hora(x.f.horaSalida) + " - " + Hora(x.f.horaLlegada)
                            + (x.f.activa && x.r.activa ? "" : " (inactiva)")
                });
            ViewData["Frecuencias"] = new SelectList(frecuencias, "Id", "Texto", form.frecuenciaIdSql);

            var aeronaves = await _context.Aeronaves.Find(Builders<Aeronave>.Filter.Empty).SortBy(a => a.matricula).ToListAsync();
            ViewData["Aeronaves"] = new SelectList(
                aeronaves.Select(a => new
                {
                    Id = a._id,
                    Texto = a.matricula + " · " + a.modelo.fabricante + " " + a.modelo.nombre
                            + (a.estado == "DISPONIBLE" ? "" : " (no disponible)")
                }),
                "Id", "Texto", form.aeronaveId);

            var estados = await _context.Catalogos.Find(c => c.tipo == "EstadoVuelo").SortBy(c => c.descripcion).ToListAsync();
            ViewData["Estados"] = new SelectList(estados, "codigo", "descripcion", form.estado);
        }

        // Valida las reglas de negocio y arma el documento con los datos EMBEBIDOS
        private async Task<Vuelo?> ArmarVueloAsync(Vuelo form, Vuelo? original)
        {
            // 1. Ruta y frecuencia elegidas (la frecuencia vive embebida dentro de la ruta)
            var ruta = await _context.Rutas
                .Find(Builders<Ruta>.Filter.ElemMatch(r => r.frecuencias, f => f.idSql == form.frecuenciaIdSql))
                .FirstOrDefaultAsync();
            if (ruta == null)
            {
                ModelState.AddModelError(nameof(Vuelo.frecuenciaIdSql), "Seleccione una frecuencia válida.");
                return null;
            }
            var frecuencia = ruta.frecuencias.First(f => f.idSql == form.frecuenciaIdSql);

            // Fecha sin hora y en UTC, igual que los vuelos cargados por el script
            var fecha = DateTime.SpecifyKind(form.fechaOperacion.Date, DateTimeKind.Utc);

            // 2. La fecha debe caer en el dia de la frecuencia (1 = lunes ... 7 = domingo)
            int dia = ((int)fecha.DayOfWeek + 6) % 7 + 1;
            if (dia != frecuencia.diaSemana)
            {
                ModelState.AddModelError(nameof(Vuelo.fechaOperacion),
                    $"La fecha cae {Dias[dia]}, pero esta frecuencia opera los {Dias[frecuencia.diaSemana]}.");
            }

            // 3. Los vuelos nuevos solo sobre rutas y frecuencias activas
            if (original == null && (!frecuencia.activa || !ruta.activa))
            {
                ModelState.AddModelError(nameof(Vuelo.frecuenciaIdSql), "La ruta o la frecuencia está inactiva.");
            }

            // 4. El estado debe existir en el catalogo
            var estadoValido = await _context.Catalogos
                .Find(c => c.tipo == "EstadoVuelo" && c.codigo == form.estado)
                .AnyAsync();
            if (!estadoValido)
            {
                ModelState.AddModelError(nameof(Vuelo.estado), "Seleccione un estado válido.");
            }

            // 5. No se repite la misma frecuencia en la misma fecha
            var filtroDuplicado = Builders<Vuelo>.Filter.Eq(v => v.frecuencia.idSql, frecuencia.idSql)
                                & Builders<Vuelo>.Filter.Eq(v => v.fechaOperacion, fecha);
            if (original != null)
            {
                filtroDuplicado &= Builders<Vuelo>.Filter.Ne(v => v._id, original._id);
            }
            if (await _context.Vuelos.Find(filtroDuplicado).AnyAsync())
            {
                ModelState.AddModelError(nameof(Vuelo.fechaOperacion), "Ya existe un vuelo de esta frecuencia en esa fecha.");
            }

            // 6. Aeronave (opcional): disponible y sin horarios cruzados ese dia
            Aeronave? aeronave = null;
            if (!string.IsNullOrEmpty(form.aeronaveId))
            {
                if (ObjectId.TryParse(form.aeronaveId, out _))
                {
                    aeronave = await _context.Aeronaves.Find(a => a._id == form.aeronaveId).FirstOrDefaultAsync();
                }

                if (aeronave == null)
                {
                    ModelState.AddModelError(nameof(Vuelo.aeronaveId), "Seleccione una aeronave válida.");
                }
                else
                {
                    bool cambiaAeronave = original?.aeronave?.aeronaveId != aeronave._id;
                    if (cambiaAeronave && aeronave.estado != "DISPONIBLE")
                    {
                        ModelState.AddModelError(nameof(Vuelo.aeronaveId), "La aeronave seleccionada no está disponible.");
                    }

                    if (form.estado != "CANCELADO")
                    {
                        var filtroMismoDia = Builders<Vuelo>.Filter.Eq(v => v.aeronave!.aeronaveId, aeronave._id)
                                           & Builders<Vuelo>.Filter.Eq(v => v.fechaOperacion, fecha)
                                           & Builders<Vuelo>.Filter.Ne(v => v.estado, "CANCELADO");
                        if (original != null)
                        {
                            filtroMismoDia &= Builders<Vuelo>.Filter.Ne(v => v._id, original._id);
                        }

                        var mismoDia = await _context.Vuelos.Find(filtroMismoDia).ToListAsync();
                        var salida = TimeSpan.Parse(frecuencia.horaSalida);
                        var llegada = TimeSpan.Parse(frecuencia.horaLlegada);
                        var margen = TimeSpan.FromMinutes(60);

                        // Gracias al embebido, el horario de cada vuelo ya viene en su documento
                        var cruce = mismoDia.FirstOrDefault(o =>
                            salida < TimeSpan.Parse(o.frecuencia.horaLlegada) + margen &&
                            TimeSpan.Parse(o.frecuencia.horaSalida) < llegada + margen);

                        if (cruce != null)
                        {
                            ModelState.AddModelError(nameof(Vuelo.aeronaveId),
                                $"La aeronave {aeronave.matricula} ya tiene el vuelo {cruce.RutaTexto} de {cruce.HorarioTexto} ese día, en ese horario o con menos de 60 minutos de diferencia.");
                        }
                    }
                }
            }

            // 7. Un vuelo con asientos asignados no cambia su programacion ni pierde la aeronave
            if (original != null)
            {
                bool cambiaProgramacion = original.frecuencia.idSql != frecuencia.idSql || original.fechaOperacion != fecha;
                bool quitaAeronave = original.aeronave != null && aeronave == null;

                if ((cambiaProgramacion || quitaAeronave) && await TieneAsignacionesAsync(original._id))
                {
                    ModelState.AddModelError("",
                        "El vuelo tiene asientos asignados: no se puede cambiar su frecuencia o fecha, ni quitarle la aeronave.");
                }
            }

            if (!ModelState.IsValid)
            {
                return null;
            }

            // 8. Armar el documento: se COPIAN (embeben) los datos de la ruta, la frecuencia y la aeronave
            return new Vuelo
            {
                _id = original?._id ?? ObjectId.GenerateNewId().ToString(),
                idSql = original?.idSql ?? 0, // en Create se asigna antes de insertar
                fechaOperacion = fecha,
                estado = form.estado,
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
                aeronave = aeronave == null ? null : new AeronaveVuelo
                {
                    aeronaveId = aeronave._id,
                    matricula = aeronave.matricula,
                    modelo = aeronave.modelo.nombre,
                    fabricante = aeronave.modelo.fabricante,
                    capacidadAsientos = aeronave.modelo.capacidadAsientos
                }
            };
        }

        private async Task<bool> TieneAsignacionesAsync(string vueloId) =>
            await _context.Asignaciones.Find(a => a.vueloId == vueloId).AnyAsync();

        // Traduce los rechazos de MongoDB ($jsonSchema e indices unicos) a un mensaje claro
        private static string MensajeMongo(MongoWriteException ex)
        {
            if (ex.WriteError?.Category == ServerErrorCategory.DuplicateKey)
                return "MongoDB rechazó el vuelo: ya existe un documento con la misma clave única.";
            if (ex.WriteError?.Code == 121)
                return "MongoDB rechazó el vuelo: el documento no cumple el esquema de validación ($jsonSchema).";
            return "Error al guardar en MongoDB: " + ex.Message;
        }

        private static string Hora(string hora) => hora.Length >= 5 ? hora.Substring(0, 5) : hora;
    }
}