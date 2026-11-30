using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace MoldeMVC_Core.Models
{
    public partial class Compra
    {
        [BsonId]
        [BsonRepresentation(BsonType.ObjectId)]
        public string _id { get; set; } = default!;
        public int idSql { get; set; } = default!;
        [BsonRepresentation(BsonType.ObjectId)]
        public string reservaId { get; set; } = default!;
        [BsonDateTimeOptions(Kind = DateTimeKind.Local)]
        public DateTime fechaCompra { get; set; } = default!;
        [BsonRepresentation(BsonType.Decimal128)]
        public decimal importe { get; set; } = default!;
        public string moneda { get; set; } = default!;
        public string estado { get; set; } = default!;
        public string claveIdempotencia { get; set; } = default!;
        public List<PagoCompra> pagos { get; set; } = new();
        public List<ComprobanteCompra> comprobantes { get; set; } = new();
    }

    public class PagoCompra
    {
        public int idSql { get; set; } = default!;
        [BsonDateTimeOptions(Kind = DateTimeKind.Local)]
        public DateTime fechaPago { get; set; } = default!;
        [BsonRepresentation(BsonType.Decimal128)]
        public decimal importe { get; set; } = default!;
        public string estado { get; set; } = default!;
        public string metodoPago { get; set; } = default!;
        public string marcaTarjeta { get; set; } = default!;
        public string ultimosCuatroDigitos { get; set; } = default!;
        public string? nombreTitular { get; set; }
        public string codigoOperacion { get; set; } = default!;
        public bool esSimulado { get; set; } = default!;
        public string? mensajeResultado { get; set; }
    }

    public class ComprobanteCompra
    {
        public int idSql { get; set; } = default!;
        public string tipo { get; set; } = default!;
        public string numero { get; set; } = default!;
        [BsonDateTimeOptions(Kind = DateTimeKind.Local)]
        public DateTime fechaEmision { get; set; } = default!;
        public string estado { get; set; } = default!;
    }
}
