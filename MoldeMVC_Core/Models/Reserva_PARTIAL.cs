using System.ComponentModel.DataAnnotations;
using System.Globalization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;

namespace MoldeMVC_Core.Models
{
    [ModelMetadataType(typeof(ReservaMetadata))]
    public partial class Reserva
    {
        [ValidateNever]
        public string CodigoTexto => string.IsNullOrEmpty(codigoReserva) ? "Sin codigo" : codigoReserva;

        [ValidateNever]
        public string FechaTexto => fechaCreacion.ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture);

        [ValidateNever]
        public string ExpiraTexto => fechaExpiracion == null ? "No expira" : fechaExpiracion.Value.ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture);

        [ValidateNever]
        public bool Vencida => estado == "PENDIENTE" && fechaExpiracion != null && fechaExpiracion < DateTime.Now;
    }

    public class ReservaMetadata
    {
        [Key]
        [ValidateNever]
        public string _id { get; set; } = default!;

        [Display(Name = "Código de reserva")]
        public string? codigoReserva { get; set; }

        [Required(ErrorMessage = "Seleccione el usuario.")]
        [Display(Name = "Usuario")]
        public string usuarioId { get; set; } = default!;

        [Display(Name = "Fecha de creación")]
        public DateTime fechaCreacion { get; set; }

        [Display(Name = "Fecha de expiración")]
        public DateTime? fechaExpiracion { get; set; }

        [Required(ErrorMessage = "Seleccione el estado.")]
        [Display(Name = "Estado")]
        public string estado { get; set; } = default!;

        [StringLength(300, ErrorMessage = "El motivo debe tener entre 10 y 300 caracteres.", MinimumLength = 10)]
        [Display(Name = "Motivo de cancelación")]
        public string? motivoCancelacion { get; set; }
    }
}
