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
        [BsonIgnore, ValidateNever]
        public Vuelo? VueloAsignado { get; set; }

        [ValidateNever]
        public string ImporteTexto => "$ " + importeTramo.ToString("N2", CultureInfo.InvariantCulture);

        public static string CodigoAsiento(Dictionary<string, string> codigos, string vueloId, int numeroAsiento)
        {
            var clave = vueloId + "-" + numeroAsiento;

            if (codigos.ContainsKey(clave))
            {
                return codigos[clave];
            }

            return numeroAsiento.ToString();
        }
    }

    public class AsignacionMetadata
    {
        [Key]
        [ValidateNever]
        public string _id { get; set; } = default!;
    }
}
