using System.ComponentModel.DataAnnotations;
using System.Globalization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;

namespace MoldeMVC_Core.Models
{
    [ModelMetadataType(typeof(RutaMetadata))]
    public partial class Ruta
    {
        [ValidateNever]
        public string RutaTexto => origen.codigoIATA + " → " + destino.codigoIATA;

        [ValidateNever]
        public string PrecioTexto => "$ " + tarifaReferencial.ToString("N2", CultureInfo.InvariantCulture);

        [ValidateNever]
        public int FrecuenciasActivas => frecuencias.Count(f => f.activa);

        [ValidateNever]
        public string EstadoTexto => activa ? "Activa" : "Inactiva";

        [ValidateNever]
        public List<string> DiasOperacion => frecuencias
            .Where(f => f.activa)
            .Select(f => f.diaSemana)
            .Distinct()
            .OrderBy(d => d)
            .Select(d => Vuelo.NombreDia(d))
            .ToList();

        public static Dictionary<string, List<int>> DiasPorDestino(List<Ruta> rutas, string origen)
        {
            var dias = new Dictionary<string, List<int>>();
            var directas = rutas.Where(r => r.origen.codigoIATA == origen && (origen == "UIO" || r.destino.codigoIATA == "UIO")).ToList();
            var destinosDirectos = directas.Select(r => r.destino.codigoIATA).ToList();

            foreach (var ruta in directas)
            {
                var lista = new List<int>();

                foreach (var frecuencia in ruta.frecuencias)
                {
                    var diaConexion = rutas.Any(c => (c.origen.codigoIATA == ruta.destino.codigoIATA || c.destino.codigoIATA == ruta.origen.codigoIATA)
                        && c.origen.codigoIATA != "UIO" && c.destino.codigoIATA != "UIO"
                        && c.frecuencias.Any(x => x.activa && x.diaSemana == frecuencia.diaSemana));

                    if (frecuencia.activa && !diaConexion && !lista.Contains(frecuencia.diaSemana))
                    {
                        lista.Add(frecuencia.diaSemana);
                    }
                }

                dias[ruta.destino.codigoIATA] = lista.OrderBy(d => d).ToList();
            }

            foreach (var ruta in rutas.Where(r => origen == "UIO" && destinosDirectos.Contains(r.origen.codigoIATA) && r.destino.codigoIATA != "UIO" && !destinosDirectos.Contains(r.destino.codigoIATA)))
            {
                var lista = new List<int>();

                foreach (var frecuencia in ruta.frecuencias)
                {
                    if (frecuencia.activa && !lista.Contains(frecuencia.diaSemana))
                    {
                        lista.Add(frecuencia.diaSemana);
                    }
                }

                dias[ruta.destino.codigoIATA] = lista.OrderBy(d => d).ToList();
            }

            return dias;
        }

        public static Dictionary<string, string> EscalasPorDestino(List<Ruta> rutas)
        {
            var escalas = new Dictionary<string, string>();

            foreach (var ruta in rutas.Where(r => r.origen.codigoIATA == "UIO"))
            {
                escalas[ruta.destino.codigoIATA] = "Vuelo directo";
            }

            var conEscala = rutas
                .Where(r => escalas.ContainsKey(r.origen.codigoIATA) && r.destino.codigoIATA != "UIO" && !escalas.ContainsKey(r.destino.codigoIATA))
                .ToList();

            foreach (var ruta in conEscala)
            {
                escalas[ruta.destino.codigoIATA] = "Con escala en " + ruta.origen.localidad;
            }

            return escalas;
        }
    }

    public class RutaMetadata
    {
        [Key]
        [ValidateNever]
        public string _id { get; set; } = default!;

        [Display(Name = "Origen")]
        public AeropuertoResumen origen { get; set; } = default!;

        [Display(Name = "Destino")]
        public AeropuertoResumen destino { get; set; } = default!;

        [Range(1, 9999999999, ErrorMessage = "La tarifa debe ser mayor que cero.")]
        [Display(Name = "Tarifa referencial (USD)")]
        public decimal tarifaReferencial { get; set; }

        [Display(Name = "Activa")]
        public bool activa { get; set; }
    }

    [ModelMetadataType(typeof(FrecuenciaRutaMetadata))]
    public partial class FrecuenciaRuta
    {
        [ValidateNever]
        public string DiaTexto => Vuelo.NombreDia(diaSemana);

        [ValidateNever]
        public string HorarioTexto => (horaSalida.Length >= 5 ? horaSalida.Substring(0, 5) : horaSalida) + " - " + (horaLlegada.Length >= 5 ? horaLlegada.Substring(0, 5) : horaLlegada);

        [ValidateNever]
        public string EstadoTexto => activa ? "Activa" : "Inactiva";

        public bool OperaEnFecha(DateTime fecha)
        {
            return Vuelo.DiaSemana(fecha) == diaSemana;
        }
    }

    public class FrecuenciaRutaMetadata
    {
        [Range(1, 7, ErrorMessage = "Seleccione el día de la semana.")]
        [Display(Name = "Día de la semana")]
        public int diaSemana { get; set; }

        [Required(ErrorMessage = "Ingrese la hora de salida.")]
        [RegularExpression("^([01][0-9]|2[0-3]):[0-5][0-9](:[0-5][0-9])?$", ErrorMessage = "Ingrese la hora con el formato HH:mm.")]
        [Display(Name = "Hora de salida")]
        public string horaSalida { get; set; } = default!;

        [Required(ErrorMessage = "Ingrese la hora de llegada.")]
        [RegularExpression("^([01][0-9]|2[0-3]):[0-5][0-9](:[0-5][0-9])?$", ErrorMessage = "Ingrese la hora con el formato HH:mm.")]
        [Display(Name = "Hora de llegada")]
        public string horaLlegada { get; set; } = default!;

        [Display(Name = "Activa")]
        public bool activa { get; set; }
    }
}
