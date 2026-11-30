using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;

namespace MoldeMVC_Core.Models
{
    [ModelMetadataType(typeof(DatosEmisorMetadata))]
    public partial class DatosEmisor
    {
    }

    public class DatosEmisorMetadata
    {
        [Key]
        [ValidateNever]
        public string _id { get; set; } = default!;
    }
}
