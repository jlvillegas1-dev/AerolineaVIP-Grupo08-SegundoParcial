using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;
using MongoDB.Bson.Serialization.Attributes;

namespace MoldeMVC_Core.Models
{
    [ModelMetadataType(typeof(AeronaveMetadata))]
    public partial class Aeronave
    {
        // ---------- REGLAS DE NEGOCIO ----------
        public bool AsientoValido(int numeroAsiento)
        {
            return asientos.Any(a => a.numeroAsiento == numeroAsiento);
        }

        public string CodigoAsiento(int numeroAsiento)
        {
            var asiento = asientos.FirstOrDefault(a => a.numeroAsiento == numeroAsiento);

            return asiento == null ? numeroAsiento.ToString() : asiento.codigo;
        }
    }

    public class AeronaveMetadata
    {
        [Key]
        [ValidateNever]
        public string _id { get; set; } = default!;

        [Required(ErrorMessage = "Ingrese la matrícula.")]
        [StringLength(15, ErrorMessage = "La matrícula debe tener máximo 15 caracteres.")]
        [RegularExpression("^[A-Za-z0-9-]+$", ErrorMessage = "La matrícula solo puede tener letras, números y guiones.")]
        [Display(Name = "Matrícula")]
        public string matricula { get; set; } = default!;

        [Required(ErrorMessage = "Seleccione el estado.")]
        [Display(Name = "Estado")]
        public string estado { get; set; } = default!;
    }

    public partial class AsientoAeronave
    {
        [BsonIgnore, ValidateNever]
        public bool Ocupado { get; set; }

        [BsonIgnore, ValidateNever]
        public bool Reservado { get; set; }

        [BsonIgnore, ValidateNever]
        public bool EnVuelo { get; set; }

        [ValidateNever]
        public string EstadoTexto => Ocupado ? "Ocupado" : "Disponible";

        [ValidateNever]
        public string ClaseEstado => Ocupado ? "text-bg-danger" : "text-bg-success";

        [ValidateNever]
        public string EstadoMapa => !EnVuelo ? "neutro" : !Ocupado ? "disponible" : Reservado ? "reservado" : "ocupado";

        [ValidateNever]
        public string TextoMapa => EstadoMapa == "neutro" ? "" : EstadoMapa == "disponible" ? "Disponible" : EstadoMapa == "reservado" ? "Reservado" : "Ocupado";

        [ValidateNever]
        public bool Bloqueado => EstadoMapa != "disponible";

        [ValidateNever]
        public string DescripcionMapa => "Asiento " + codigo + ", " + ubicacion + (TextoMapa == "" ? "" : ", " + TextoMapa.ToLower());
    }
}
