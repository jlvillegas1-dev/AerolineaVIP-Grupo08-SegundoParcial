using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;
using MongoDB.Bson.Serialization.Attributes;

namespace MoldeMVC_Core.Models
{
    [ModelMetadataType(typeof(ItinerarioMetadata))]
    public partial class Itinerario
    {
        [ValidateNever]
        public int NumeroTramos => tramos.Count;

        [BsonIgnore, ValidateNever]
        public List<Vuelo> VuelosOpcion { get; set; } = new();

        [BsonIgnore, ValidateNever]
        public int AsientosLibres { get; set; }

        [BsonIgnore, ValidateNever]
        public string Turno { get; set; } = "";

        [BsonIgnore, ValidateNever]
        public string EscalasTexto { get; set; } = "";

        [BsonIgnore, ValidateNever]
        public bool IdaYVuelta { get; set; }

        [BsonIgnore, ValidateNever]
        public bool Cancelado { get; set; }

        [BsonIgnore, ValidateNever]
        public bool SinAeronave { get; set; }

        [BsonIgnore, ValidateNever]
        public bool Vendible { get; set; }

        [BsonIgnore, ValidateNever]
        public bool Seleccionable { get; set; }

        public void CalcularOpcion(Dictionary<string, Vuelo> vuelos, int pasajeros)
        {
            VuelosOpcion = tramos
                .OrderBy(t => t.orden)
                .Select(t => vuelos[t.vueloId])
                .ToList();

            if (VuelosOpcion.Count == 0)
            {
                return;
            }

            AsientosLibres = VuelosOpcion[0].AsientosDisponibles ?? 0;

            foreach (var vuelo in VuelosOpcion)
            {
                if ((vuelo.AsientosDisponibles ?? 0) < AsientosLibres)
                {
                    AsientosLibres = vuelo.AsientosDisponibles ?? 0;
                }
            }

            var hora = TimeSpan.Parse(VuelosOpcion[0].frecuencia.horaSalida).Hours;
            Turno = hora < 12 ? "manana" : hora < 18 ? "tarde" : "noche";

            IdaYVuelta = Vuelo.EsIdaYVuelta(VuelosOpcion);
            Cancelado = VuelosOpcion.Any(v => v.estado == "CANCELADO");
            SinAeronave = VuelosOpcion.Any(v => v.aeronave == null);
            Vendible = !VuelosOpcion.Any(v => !v.Comercializable);
            Seleccionable = Vendible && AsientosLibres >= pasajeros;

            if (IdaYVuelta)
            {
                EscalasTexto = "Ida y vuelta · " + VuelosOpcion.Count + " tramos";
            }
            else if (VuelosOpcion.Count == 1)
            {
                EscalasTexto = "Solo ida · Directo";
            }
            else
            {
                EscalasTexto = "Solo ida · " + (VuelosOpcion.Count - 1) + " escala en " + VuelosOpcion[0].ruta.destino.localidad;
            }
        }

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
