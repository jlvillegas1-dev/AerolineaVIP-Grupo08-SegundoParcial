using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace MoldeMVC_Core.Models
{
    public partial class Vuelo
    {
        [BsonId]
        [BsonRepresentation(BsonType.ObjectId)]
        public string _id { get; set; } = default!;
        public int idSql { get; set; } = default!;

        [BsonDateTimeOptions(DateOnly = true)]
        public DateTime fechaOperacion { get; set; } = default!;

        public string estado { get; set; } = default!;

        public RutaVuelo ruta { get; set; } = default!;
        public FrecuenciaVuelo frecuencia { get; set; } = default!;
        public AeronaveVuelo? aeronave { get; set; }
    }

    public class RutaVuelo
    {
        [BsonRepresentation(BsonType.ObjectId)]
        public string rutaId { get; set; } = default!;
        [BsonRepresentation(BsonType.Decimal128)]
        public decimal tarifaReferencial { get; set; } = default!;
        public AeropuertoResumen origen { get; set; } = default!;
        public AeropuertoResumen destino { get; set; } = default!;
    }

    public partial class AeropuertoResumen
    {
        [BsonRepresentation(BsonType.ObjectId)]
        public string aeropuertoId { get; set; } = default!;
        public string codigoIATA { get; set; } = default!;
        public string nombre { get; set; } = default!;
        public string localidad { get; set; } = default!;
    }

    public class FrecuenciaVuelo
    {
        public int idSql { get; set; } = default!;
        public int diaSemana { get; set; } = default!;
        public string horaSalida { get; set; } = default!;
        public string horaLlegada { get; set; } = default!;
    }

    public class AeronaveVuelo
    {
        [BsonRepresentation(BsonType.ObjectId)]
        public string aeronaveId { get; set; } = default!;
        public string matricula { get; set; } = default!;
        public string modelo { get; set; } = default!;
        public string fabricante { get; set; } = default!;
        public int capacidadAsientos { get; set; } = default!;
    }
}
