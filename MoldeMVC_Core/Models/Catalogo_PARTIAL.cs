using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;

namespace MoldeMVC_Core.Models
{
    [ModelMetadataType(typeof(CatalogoMetadata))]
    public partial class Catalogo
    {
    }

    public class CatalogoMetadata
    {
        [Key]
        [ValidateNever]
        public string _id { get; set; } = default!;
    }
}
