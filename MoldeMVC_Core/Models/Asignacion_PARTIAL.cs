using System.ComponentModel.DataAnnotations;
using System.Globalization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;
using MongoDB.Bson.Serialization.Attributes;

namespace MoldeMVC_Core.Models
{
    [ModelMetadataType(typeof(AsignacionMetadata))]
    public partial class Asignacion
    {
        // ---------- CAMPOS DEL FORMULARIO (no se guardan en MongoDB) ----------
        [BsonIgnore]
        public string? codigoReserva { get; set; }

        [BsonIgnore]
        public string? numeroDocumento { get; set; }

        [BsonIgnore]
        public List<string> seleccionados { get; set; } = new();

        // ---------- LOGICA DE NEGOCIO (calculos) ----------
        [BsonIgnore, ValidateNever]
        public Vuelo? VueloAsignado { get; set; }

        [ValidateNever]
        public string ImporteTexto => "$ " + importeTramo.ToString("N2", CultureInfo.InvariantCulture);

        [ValidateNever]
        public bool CheckInCompletado => checkIn != null && checkIn.estado == "COMPLETADO";

        [ValidateNever]
        public string NumeroPaseAbordar => checkIn == null ? "" : "PB-" + checkIn.idSql.ToString("D6");

        public static string CodigoAsiento(Dictionary<string, string> codigos, string vueloId, int numeroAsiento)
        {
            var clave = vueloId + "-" + numeroAsiento;

            if (codigos.ContainsKey(clave))
            {
                return codigos[clave];
            }

            return numeroAsiento.ToString();
        }

        public static Dictionary<string, int> NumerarTramos(List<Asignacion> asignaciones)
        {
            var tramos = new Dictionary<string, int>();

            foreach (var asignacion in asignaciones)
            {
                if (!tramos.ContainsKey(asignacion.vueloId))
                {
                    tramos[asignacion.vueloId] = tramos.Count + 1;
                }
            }

            return tramos;
        }

        public static decimal Total(List<Asignacion> asignaciones)
        {
            decimal total = 0;

            foreach (var asignacion in asignaciones)
            {
                total += asignacion.importeTramo;
            }

            return total;
        }

        // ---------- REGLAS DE NEGOCIO ----------
        public const int HorasAperturaCheckIn = 48;

        public string Elegibilidad(Vuelo vuelo, DateTime ahora)
        {
            if (CheckInCompletado)
            {
                return "completado";
            }

            if (estado != "CONFIRMADA" || vuelo.estado == "CANCELADO")
            {
                return "no_valido";
            }

            if (ahora < vuelo.Salida.AddHours(-HorasAperturaCheckIn))
            {
                return "no_habilitado";
            }

            if (ahora >= vuelo.Salida)
            {
                return "cerrado";
            }

            return "elegible";
        }

        public bool GanaElAsiento(List<Asignacion> asignacionesDelAsiento)
        {
            var primera = asignacionesDelAsiento
                .OrderBy(a => a._id)
                .FirstOrDefault();

            return primera == null || primera._id == _id;
        }
    }

    public class AsignacionMetadata
    {
        [Key]
        [ValidateNever]
        public string _id { get; set; } = default!;

        [ValidateNever]
        public string reservaId { get; set; } = default!;

        [ValidateNever]
        public string pasajeroId { get; set; } = default!;

        [ValidateNever]
        public string vueloId { get; set; } = default!;

        [ValidateNever]
        public string estado { get; set; } = default!;

        [Required(ErrorMessage = "Ingrese el código de reserva.")]
        [RegularExpression("^[Rr][Vv][0-9]{8}$", ErrorMessage = "El código debe tener el formato RV seguido de 8 dígitos.")]
        [Display(Name = "Código de reserva")]
        public string? codigoReserva { get; set; }

        [Required(ErrorMessage = "Ingrese el número de documento.")]
        [StringLength(20, ErrorMessage = "El documento debe tener entre 5 y 20 caracteres.", MinimumLength = 5)]
        [RegularExpression("^[A-Za-z0-9]+$", ErrorMessage = "El documento solo puede tener letras y números.")]
        [Display(Name = "Número de documento del pasajero")]
        public string? numeroDocumento { get; set; }
    }
}
