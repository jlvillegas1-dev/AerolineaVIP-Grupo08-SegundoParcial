using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace MoldeMVC_Core.Models
{
    public partial class Reserva
    {
        [BsonId]
        [BsonRepresentation(BsonType.ObjectId)]
        public string _id { get; set; } = default!;
        public int idSql { get; set; } = default!;
        public string? codigoReserva { get; set; }
        public string usuarioId { get; set; } = default!;
        [BsonDateTimeOptions(Kind = DateTimeKind.Local)]
        public DateTime fechaCreacion { get; set; } = default!;
        [BsonDateTimeOptions(Kind = DateTimeKind.Local)]
        public DateTime? fechaExpiracion { get; set; }
        public string estado { get; set; } = default!;
        public string? motivoCancelacion { get; set; }
    }
}
