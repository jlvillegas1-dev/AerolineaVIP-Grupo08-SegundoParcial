using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace MoldeMVC_Core.Models
{
    public partial class Asignacion
    {
        [BsonId]
        [BsonRepresentation(BsonType.ObjectId)]
        public string _id { get; set; } = default!;
        public int idSql { get; set; } = default!;

        [BsonRepresentation(BsonType.ObjectId)]
        public string reservaId { get; set; } = default!;

        [BsonRepresentation(BsonType.ObjectId)]
        public string pasajeroId { get; set; } = default!;

        [BsonRepresentation(BsonType.ObjectId)]
        public string vueloId { get; set; } = default!;

        public int numeroAsiento { get; set; } = default!;
        [BsonRepresentation(BsonType.Decimal128)]
        public decimal importeTramo { get; set; } = default!;
        public string estado { get; set; } = default!;
        [BsonDateTimeOptions(Kind = DateTimeKind.Local)]
        public DateTime fechaAsignacion { get; set; } = default!;
        public CheckInAsignacion? checkIn { get; set; }
    }

    public class CheckInAsignacion
    {
        public int idSql { get; set; } = default!;
        [BsonDateTimeOptions(Kind = DateTimeKind.Local)]
        public DateTime fechaRegistro { get; set; } = default!;
        public string estado { get; set; } = default!;
    }
}
