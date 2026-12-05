using System.ComponentModel.DataAnnotations;
using System.Globalization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;
using MongoDB.Bson.Serialization.Attributes;

namespace MoldeMVC_Core.Models
{
    // CLASE PARCIAL de Vuelo
    // [ModelMetadataType] une esta clase con VueloMetadata: ASP.NET lee las
    // validaciones de alli como si estuvieran escritas en la entidad.
    [ModelMetadataType(typeof(VueloMetadata))]
    public partial class Vuelo
    {
        // ---------- CAMPOS DEL FORMULARIO (no se guardan en MongoDB) ----------
        [BsonIgnore]
        public int? frecuenciaIdSql { get; set; }

        [BsonIgnore]
        public string? aeronaveId { get; set; }

        [BsonIgnore]
        public DateTime? fechaDesde { get; set; }

        [BsonIgnore]
        public DateTime? fechaHasta { get; set; }

        // ---------- LOGICA DE NEGOCIO (calculos) ----------
        private static readonly string[] Dias = { "", "Lunes", "Martes", "Miércoles", "Jueves", "Viernes", "Sábado", "Domingo" };

        [BsonIgnore, ValidateNever]
        public int AsientosOcupados { get; set; }

        [BsonIgnore, ValidateNever]
        public List<AsientoAeronave> Asientos { get; set; } = new();

        [ValidateNever]
        public decimal Precio => ruta.tarifaReferencial;

        [ValidateNever]
        public string PrecioTexto => "$ " + Precio.ToString("N2", CultureInfo.InvariantCulture);

        [ValidateNever]
        public string RutaTexto => ruta.origen.codigoIATA + " → " + ruta.destino.codigoIATA;

        [ValidateNever]
        public string OrigenTexto => ruta.origen.nombre + " (" + ruta.origen.localidad + ")";

        [ValidateNever]
        public string DestinoTexto => ruta.destino.nombre + " (" + ruta.destino.localidad + ")";

        [ValidateNever]
        public string FechaTexto => fechaOperacion.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);

        [ValidateNever]
        public string DiaTexto => frecuencia.diaSemana >= 1 && frecuencia.diaSemana <= 7 ? Dias[frecuencia.diaSemana] : "";

        [ValidateNever]
        public string HorarioTexto => Hora(frecuencia.horaSalida) + " - " + Hora(frecuencia.horaLlegada);

        [ValidateNever]
        public bool TieneAeronave => aeronave != null;

        [ValidateNever]
        public string AeronaveTexto => aeronave == null ? "Sin aeronave asignada" : aeronave.matricula + " · " + aeronave.fabricante + " " + aeronave.modelo;

        [ValidateNever]
        public int? Capacidad => aeronave?.capacidadAsientos;

        [ValidateNever]
        public int? AsientosDisponibles => aeronave == null ? null : Math.Max(0, aeronave.capacidadAsientos - AsientosOcupados);

        [ValidateNever]
        public string DisponibilidadTexto => AsientosDisponibles == null ? "Sin aeronave" : AsientosDisponibles + " de " + Capacidad;

        [ValidateNever]
        public string ClaseDisponibilidad => AsientosDisponibles == null ? "text-bg-secondary" : AsientosDisponibles == 0 ? "text-bg-danger" : "text-bg-success";

        [ValidateNever]
        public double PorcentajeOcupacion => (Capacidad ?? 0) == 0 ? 0 : AsientosOcupados * 100.0 / (Capacidad ?? 0);

        [ValidateNever]
        public int AsientosReservados => Asientos.Count(a => a.Reservado);

        [ValidateNever]
        public int AsientosConfirmados => Asientos.Count(a => a.Ocupado && !a.Reservado);

        [ValidateNever]
        public string CodigoTexto => "VIP" + idSql.ToString("D5");

        [ValidateNever]
        public DateTime Salida => fechaOperacion.Date.Add(TimeSpan.Parse(frecuencia.horaSalida));

        [ValidateNever]
        public DateTime Llegada => fechaOperacion.Date.Add(TimeSpan.Parse(frecuencia.horaLlegada));

        [ValidateNever]
        public bool Comercializable => ComercializableEn(DateTime.Now);

        private static string Hora(string hora)
        {
            return hora.Length >= 5 ? hora.Substring(0, 5) : hora;
        }

        public static string NombreDia(int diaSemana)
        {
            return diaSemana >= 1 && diaSemana <= 7 ? Dias[diaSemana] : "";
        }

        public static int DiaSemana(DateTime fecha)
        {
            return fecha.DayOfWeek == DayOfWeek.Sunday ? 7 : (int)fecha.DayOfWeek;
        }

        // Cuenta cuantos asientos ocupa cada vuelo y lo asigna a cada vuelo de la lista
        public static void CalcularOcupacion(IEnumerable<Vuelo> vuelos, IEnumerable<Asignacion> asignacionesQueOcupan)
        {
            var ocupadosPorVuelo = asignacionesQueOcupan
                .GroupBy(a => a.vueloId)
                .ToDictionary(g => g.Key, g => g.Count());

            foreach (var vuelo in vuelos)
            {
                vuelo.AsientosOcupados = ocupadosPorVuelo.GetValueOrDefault(vuelo._id, 0);
            }
        }

        // Arma el listado de asientos de la aeronave marcando los ocupados
        public void CalcularAsientos(Aeronave? aeronaveCompleta, IEnumerable<Asignacion> asignacionesQueOcupan)
        {
            var numerosOcupados = asignacionesQueOcupan
                .Where(a => a.vueloId == _id)
                .Select(a => a.numeroAsiento)
                .ToHashSet();

            var numerosReservados = asignacionesQueOcupan
                .Where(a => a.vueloId == _id && a.estado == "PENDIENTE")
                .Select(a => a.numeroAsiento)
                .ToHashSet();

            AsientosOcupados = numerosOcupados.Count;
            Asientos = aeronaveCompleta == null
                ? new List<AsientoAeronave>()
                : aeronaveCompleta.asientos
                    .OrderBy(a => a.numeroAsiento)
                    .Select(a => new AsientoAeronave
                    {
                        numeroAsiento = a.numeroAsiento,
                        codigo = a.codigo,
                        fila = a.fila,
                        lado = a.lado,
                        ubicacion = a.ubicacion,
                        Ocupado = numerosOcupados.Contains(a.numeroAsiento),
                        Reservado = numerosReservados.Contains(a.numeroAsiento),
                        EnVuelo = true
                    })
                    .ToList();
        }

        public static bool EsIdaYVuelta(List<Vuelo> vuelos)
        {
            return vuelos.Count > 1 && vuelos[vuelos.Count - 1].ruta.destino.codigoIATA == vuelos[0].ruta.origen.codigoIATA;
        }

        public static AeropuertoResumen DestinoPrincipal(List<Vuelo> vuelos)
        {
            if (EsIdaYVuelta(vuelos))
            {
                return vuelos[(vuelos.Count / 2) - 1].ruta.destino;
            }

            return vuelos[vuelos.Count - 1].ruta.destino;
        }

        public static string TextoRuta(List<Vuelo> vuelos)
        {
            if (vuelos.Count == 0)
            {
                return "—";
            }

            var texto = vuelos[0].ruta.origen.localidad + " → " + DestinoPrincipal(vuelos).localidad;

            if (EsIdaYVuelta(vuelos))
            {
                texto += " → " + vuelos[0].ruta.origen.localidad;
            }

            return texto;
        }

        // ---------- REGLAS DE NEGOCIO ----------
        public const int CapacidadMaxima = 7;

        public const int MinutosEntreVuelos = 60;

        public bool PuedeRegistrarOcupacion(int asientosSolicitados)
        {
            if (aeronave == null || asientosSolicitados < 1)
            {
                return false;
            }

            var capacidad = Math.Min(aeronave.capacidadAsientos, CapacidadMaxima);

            return AsientosOcupados + asientosSolicitados <= capacidad;
        }

        public bool FechaCoincideConFrecuencia()
        {
            return DiaSemana(fechaOperacion) == frecuencia.diaSemana;
        }

        public static bool HorariosEnConflicto(string horaSalida, string horaLlegada, string otraSalida, string otraLlegada)
        {
            var margen = TimeSpan.FromMinutes(MinutosEntreVuelos);
            var salida = TimeSpan.Parse(horaSalida);
            var llegada = TimeSpan.Parse(horaLlegada);
            var salidaOtro = TimeSpan.Parse(otraSalida);
            var llegadaOtro = TimeSpan.Parse(otraLlegada);

            return salida < llegadaOtro + margen && salidaOtro < llegada + margen;
        }

        public const int DiasAnticipacionGeneracion = 7;

        public const int MaximoDiasGeneracion = 92;

        public string ErrorRangoGeneracion(DateTime hoy)
        {
            if (fechaDesde == null || fechaHasta == null)
            {
                return "Ingrese las fechas desde y hasta para generar vuelos.";
            }

            if (fechaDesde.Value.Date < hoy.Date.AddDays(DiasAnticipacionGeneracion))
            {
                return "Para generar vuelos la fecha desde debe ser desde el " + hoy.Date.AddDays(DiasAnticipacionGeneracion).ToString("dd/MM/yyyy") + " (" + DiasAnticipacionGeneracion + " días de anticipación).";
            }

            if (fechaHasta.Value.Date < fechaDesde.Value.Date || (fechaHasta.Value.Date - fechaDesde.Value.Date).TotalDays > MaximoDiasGeneracion)
            {
                return "El rango para generar vuelos no puede superar " + MaximoDiasGeneracion + " días y la fecha hasta no puede ser anterior a la fecha desde.";
            }

            return "";
        }

        public static List<DateTime> DiasDelRango(DateTime desde, DateTime hasta)
        {
            var cantidad = (hasta.Date - desde.Date).Days + 1;

            if (cantidad < 1)
            {
                return new List<DateTime>();
            }

            return Enumerable.Range(0, cantidad)
                .Select(dia => desde.Date.AddDays(dia))
                .ToList();
        }

        public bool ComercializableEn(DateTime ahora)
        {
            return aeronave != null && (estado == "PROGRAMADO" || estado == "CONFIRMADO") && Salida > ahora;
        }

        public static bool HayCupoPara(List<Vuelo> vuelos, int pasajeros)
        {
            return !vuelos.Any(v => !(v.Comercializable && v.AsientosDisponibles >= pasajeros));
        }
    }

    // ---------- METADATA: validaciones y nombres para mostrar ----------
    // Mismos nombres de propiedad que la entidad. Solo lleva Data Annotations.
    public class VueloMetadata
    {
        [Key]
        [ValidateNever]
        public string _id { get; set; } = default!;

        [Display(Name = "Fecha de operación")]
        [Required(ErrorMessage = "La fecha de operación es obligatoria.")]
        [DataType(DataType.Date)]
        public DateTime fechaOperacion { get; set; }

        [Display(Name = "Estado")]
        [Required(ErrorMessage = "El estado es obligatorio.")]
        [StringLength(20)]
        public string estado { get; set; } = default!;

        [Display(Name = "Ruta")]
        [ValidateNever]
        public RutaVuelo ruta { get; set; } = default!;

        [Display(Name = "Frecuencia")]
        [ValidateNever]
        public FrecuenciaVuelo frecuencia { get; set; } = default!;

        [Display(Name = "Aeronave")]
        public AeronaveVuelo? aeronave { get; set; }

        [Display(Name = "Frecuencia (ruta, día y horario)")]
        [Required(ErrorMessage = "Seleccione una frecuencia.")]
        public int? frecuenciaIdSql { get; set; }

        [Display(Name = "Aeronave")]
        public string? aeronaveId { get; set; }

        [DataType(DataType.Date)]
        [Display(Name = "Generar desde")]
        public DateTime? fechaDesde { get; set; }

        [DataType(DataType.Date)]
        [Display(Name = "Generar hasta")]
        public DateTime? fechaHasta { get; set; }
    }

    [ModelMetadataType(typeof(AeropuertoResumenMetadata))]
    public partial class AeropuertoResumen
    {
    }

    public class AeropuertoResumenMetadata
    {
        [Required(ErrorMessage = "Seleccione el aeropuerto.")]
        public string aeropuertoId { get; set; } = default!;
    }
}
