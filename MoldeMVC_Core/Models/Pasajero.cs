using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace MoldeMVC_Core.Models
{
    public partial class Pasajero
    {
        [BsonId]
        [BsonRepresentation(BsonType.ObjectId)]
        public string _id { get; set; } = default!;
        public int idSql { get; set; } = default!;
        public TipoDocumento tipoDocumento { get; set; } = default!;

        public string numeroDocumento { get; set; } = default!;

        public string nombres { get; set; } = default!;

        public string apellidos { get; set; } = default!;

        [BsonDateTimeOptions(DateOnly = true)]
        public DateTime? fechaNacimiento { get; set; }

        public string? correo { get; set; }

        public string? telefono { get; set; }

        [BsonDateTimeOptions(Kind = DateTimeKind.Local)]
        public DateTime fechaRegistro { get; set; } = default!;
    }

    public partial class TipoDocumento
    {
        public string codigo { get; set; } = default!;
        public string descripcion { get; set; } = default!;
    }
}
