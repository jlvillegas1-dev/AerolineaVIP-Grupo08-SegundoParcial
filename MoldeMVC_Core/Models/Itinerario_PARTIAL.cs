using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;

namespace MoldeMVC_Core.Models
{
    [ModelMetadataType(typeof(ItinerarioMetadata))]
    public partial class Itinerario
    {
        [ValidateNever]
        public int NumeroTramos => tramos.Count;

        // ---------- REGLAS DE NEGOCIO ----------
        public const int MinutosConexion = 60;

        public const int MaximoTramos = 4;

        public static bool ConexionValida(Vuelo anterior, Vuelo siguiente)
        {
            return anterior.ruta.destino.codigoIATA == siguiente.ruta.origen.codigoIATA
                && siguiente.Salida >= anterior.Llegada.AddMinutes(MinutosConexion);
        }

        public static bool TramosContinuos(List<Vuelo> vuelosEnOrden)
        {
            Vuelo? anterior = null;

            foreach (var vuelo in vuelosEnOrden)
            {
                if (anterior != null && !ConexionValida(anterior, vuelo))
                {
                    return false;
                }

                anterior = vuelo;
            }

            return true;
        }
    }

    public class ItinerarioMetadata
    {
        [Key]
        [ValidateNever]
        public string _id { get; set; } = default!;

        [Required(ErrorMessage = "Ingrese la referencia.")]
        [StringLength(20, ErrorMessage = "La referencia debe tener máximo 20 caracteres.")]
        [Display(Name = "Referencia")]
        public string referencia { get; set; } = default!;

        [Required(ErrorMessage = "Ingrese el nombre.")]
        [StringLength(150, ErrorMessage = "El nombre debe tener máximo 150 caracteres.")]
        [Display(Name = "Nombre")]
        public string nombre { get; set; } = default!;

        [Required(ErrorMessage = "Seleccione el estado.")]
        [Display(Name = "Estado")]
        public string estado { get; set; } = default!;
    }

    [ModelMetadataType(typeof(TramoItinerarioMetadata))]
    public partial class TramoItinerario
    {
    }

    public class TramoItinerarioMetadata
    {
        [Range(1, 4, ErrorMessage = "El orden debe estar entre 1 y 4.")]
        [Display(Name = "Orden")]
        public int orden { get; set; }

        [Required(ErrorMessage = "Seleccione el vuelo.")]
        [Display(Name = "Vuelo")]
        public string vueloId { get; set; } = default!;
    }
}
