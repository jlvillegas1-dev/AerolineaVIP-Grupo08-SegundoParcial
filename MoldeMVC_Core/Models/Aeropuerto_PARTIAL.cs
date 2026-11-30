using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;

namespace MoldeMVC_Core.Models
{
    [ModelMetadataType(typeof(AeropuertoMetadata))]
    public partial class Aeropuerto
    {
        [ValidateNever]
        public string EstadoTexto => activo ? "Activo" : "Inactivo";
    }

    public class AeropuertoMetadata
    {
        [Key]
        [ValidateNever]
        public string _id { get; set; } = default!;

        [Required(ErrorMessage = "Ingrese el código IATA.")]
        [RegularExpression("^[A-Za-z]{3}$", ErrorMessage = "El código IATA debe tener 3 letras.")]
        [Display(Name = "Código IATA")]
        public string codigoIATA { get; set; } = default!;

        [Required(ErrorMessage = "Ingrese el nombre.")]
        [StringLength(150, ErrorMessage = "El nombre debe tener máximo 150 caracteres.")]
        [Display(Name = "Nombre")]
        public string nombre { get; set; } = default!;

        [Required(ErrorMessage = "Ingrese la localidad.")]
        [StringLength(100, ErrorMessage = "La localidad debe tener máximo 100 caracteres.")]
        [Display(Name = "Localidad")]
        public string localidad { get; set; } = default!;

        [Display(Name = "Activo")]
        public bool activo { get; set; }
    }
}
