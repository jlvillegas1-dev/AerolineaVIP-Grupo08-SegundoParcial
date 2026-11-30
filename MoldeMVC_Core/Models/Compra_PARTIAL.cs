using System.ComponentModel.DataAnnotations;
using System.Globalization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;

namespace MoldeMVC_Core.Models
{
    [ModelMetadataType(typeof(CompraMetadata))]
    public partial class Compra
    {
        [ValidateNever]
        public string FechaTexto => fechaCompra.ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture);

        [ValidateNever]
        public string ImporteTexto => "$ " + importe.ToString("N2", CultureInfo.InvariantCulture) + " " + moneda;
    }

    public class CompraMetadata
    {
        [Key]
        [ValidateNever]
        public string _id { get; set; } = default!;
    }
}
