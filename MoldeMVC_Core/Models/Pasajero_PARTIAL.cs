using System.ComponentModel.DataAnnotations;
using System.Globalization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;
using MongoDB.Bson.Serialization.Attributes;

namespace MoldeMVC_Core.Models
{
    [ModelMetadataType(typeof(PasajeroMetadata))]
    public partial class Pasajero
    {
        [BsonIgnore, ValidateNever]
        public List<Asignacion> Viajes { get; set; } = new();

        [ValidateNever]
        public string NombreCompleto => nombres + " " + apellidos;

        [ValidateNever]
        public string DocumentoTexto => tipoDocumento.descripcion + ": " + numeroDocumento;

        [ValidateNever]
        public string FechaNacimientoTexto => fechaNacimiento == null ? "No registrada" : fechaNacimiento.Value.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);

        [ValidateNever]
        public string EdadTexto => CalcularEdad() == null ? "—" : CalcularEdad() + " años";

        [ValidateNever]
        public string CorreoTexto => string.IsNullOrWhiteSpace(correo) ? "—" : correo;

        [ValidateNever]
        public string TelefonoTexto => string.IsNullOrWhiteSpace(telefono) ? "—" : telefono;

        [ValidateNever]
        public string RegistroTexto => fechaRegistro.ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture);

        private int? CalcularEdad()
        {
            if (fechaNacimiento == null)
            {
                return null;
            }
            var hoy = DateTime.Today;
            var edad = hoy.Year - fechaNacimiento.Value.Year;
            if (fechaNacimiento.Value.Date > hoy.AddYears(-edad))
            {
                edad--;
            }
            return edad;
        }

        public bool CedulaValida(string cedula)
        {
            if (string.IsNullOrEmpty(cedula) || cedula.Length != 10)
            {
                return false;
            }

            foreach (var caracter in cedula)
            {
                if (caracter < '0' || caracter > '9')
                {
                    return false;
                }
            }

            var suma = 0;
            var posicionPar = true;

            foreach (var caracter in cedula.Substring(0, 9))
            {
                var digito = caracter - '0';

                if (posicionPar)
                {
                    var multiplicado = digito * 2;
                    suma += (multiplicado > 9) ? multiplicado - 9 : multiplicado;
                }
                else
                {
                    suma += digito;
                }

                posicionPar = !posicionPar;
            }

            var ultimoDigito = cedula[9] - '0';
            var modulo = suma % 10;

            return (modulo == 0 && ultimoDigito == 0) || (10 - modulo == ultimoDigito);
        }

        public bool FechaNacimientoValida()
        {
            if (fechaNacimiento == null)
            {
                return true;
            }

            return fechaNacimiento.Value.Date <= DateTime.Today && fechaNacimiento.Value.Year >= 1900;
        }

        // Une las asignaciones del pasajero con los datos del vuelo (referencia vueloId)
        public void CalcularViajes(IEnumerable<Asignacion> asignaciones, IEnumerable<Vuelo> vuelos)
        {
            var vuelosPorId = vuelos.ToDictionary(v => v._id);

            foreach (var asignacion in asignaciones)
            {
                asignacion.VueloAsignado = vuelosPorId.GetValueOrDefault(asignacion.vueloId);
            }

            Viajes = asignaciones
                .Where(a => a.VueloAsignado != null)
                .OrderBy(a => a.VueloAsignado?.fechaOperacion)
                .ToList();
        }
    }

    public class PasajeroMetadata
    {
        [Key]
        [ValidateNever]
        public string _id { get; set; } = default!;

        [Required(ErrorMessage = "Ingrese el número de documento.")]
        [StringLength(20, ErrorMessage = "El documento debe tener entre 5 y 20 caracteres.", MinimumLength = 5)]
        [RegularExpression("^[A-Za-z0-9]+$", ErrorMessage = "El documento solo puede tener letras y números.")]
        [Display(Name = "Número de documento")]
        public string numeroDocumento { get; set; } = default!;

        [Required(ErrorMessage = "Ingrese los nombres.")]
        [StringLength(100, ErrorMessage = "Los nombres deben tener máximo 100 caracteres.")]
        [RegularExpression("^[A-Za-zÁÉÍÓÚáéíóúÑñÜü ]+$", ErrorMessage = "Los nombres solo pueden tener letras y espacios.")]
        [Display(Name = "Nombres")]
        public string nombres { get; set; } = default!;

        [Required(ErrorMessage = "Ingrese los apellidos.")]
        [StringLength(100, ErrorMessage = "Los apellidos deben tener máximo 100 caracteres.")]
        [RegularExpression("^[A-Za-zÁÉÍÓÚáéíóúÑñÜü ]+$", ErrorMessage = "Los apellidos solo pueden tener letras y espacios.")]
        [Display(Name = "Apellidos")]
        public string apellidos { get; set; } = default!;

        [DataType(DataType.Date)]
        [Display(Name = "Fecha de nacimiento")]
        public DateTime? fechaNacimiento { get; set; }

        [EmailAddress(ErrorMessage = "Ingrese un correo válido.")]
        [StringLength(256, ErrorMessage = "El correo debe tener máximo 256 caracteres.")]
        [Display(Name = "Correo")]
        public string? correo { get; set; }

        [RegularExpression("^[+]?[0-9 ]{7,20}$", ErrorMessage = "El teléfono solo puede tener números, espacios y el signo +.")]
        [Display(Name = "Teléfono")]
        public string? telefono { get; set; }

        [Display(Name = "Fecha de registro")]
        public DateTime fechaRegistro { get; set; }
    }

    [ModelMetadataType(typeof(TipoDocumentoMetadata))]
    public partial class TipoDocumento
    {
    }

    public class TipoDocumentoMetadata
    {
        [Required(ErrorMessage = "Seleccione el tipo de documento.")]
        [Display(Name = "Tipo de documento")]
        public string codigo { get; set; } = default!;

        [ValidateNever]
        public string descripcion { get; set; } = default!;
    }
}
