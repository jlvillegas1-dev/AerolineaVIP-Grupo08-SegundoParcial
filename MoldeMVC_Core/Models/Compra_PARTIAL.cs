using System.ComponentModel.DataAnnotations;
using System.Globalization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;
using MongoDB.Bson.Serialization.Attributes;

namespace MoldeMVC_Core.Models
{
    [ModelMetadataType(typeof(CompraMetadata))]
    public partial class Compra
    {
        // ---------- CAMPOS DEL FORMULARIO (no se guardan en MongoDB) ----------
        [BsonIgnore]
        public string? metodoPago { get; set; }

        [BsonIgnore]
        public string? marcaTarjeta { get; set; }

        [BsonIgnore]
        public string? numeroTarjeta { get; set; }

        [BsonIgnore]
        public string? nombreTitular { get; set; }

        [BsonIgnore]
        public string? vencimiento { get; set; }

        [BsonIgnore]
        public string? codigoSeguridad { get; set; }

        // ---------- LOGICA DE NEGOCIO (calculos) ----------
        [ValidateNever]
        public string FechaTexto => fechaCompra.ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture);

        [ValidateNever]
        public string ImporteTexto => "$ " + importe.ToString("N2", CultureInfo.InvariantCulture) + " " + moneda;

        [ValidateNever]
        public string NumeroLimpio => (numeroTarjeta ?? "").Replace(" ", "");

        [ValidateNever]
        public bool EstaPagada => estado == "PAGADA" && pagos.Any(p => p.estado == "APROBADO");

        // ---------- REGLAS DE NEGOCIO ----------
        public bool NumeroValidoParaMarca(Catalogo marca)
        {
            return marca.longitudNumero != null && NumeroLimpio.Length == marca.longitudNumero && SoloDigitos(NumeroLimpio);
        }

        public bool CodigoValidoParaMarca(Catalogo marca)
        {
            var codigo = codigoSeguridad ?? "";

            return marca.longitudCodigoSeguridad != null && codigo.Length == marca.longitudCodigoSeguridad && SoloDigitos(codigo);
        }

        public bool TarjetaVencida(DateTime hoy)
        {
            var texto = (vencimiento ?? "").Trim();

            if (texto.Length != 5 || texto.Substring(2, 1) != "/" || !SoloDigitos(texto.Substring(0, 2)) || !SoloDigitos(texto.Substring(3, 2)))
            {
                return true;
            }

            var mes = int.Parse(texto.Substring(0, 2));
            var anio = 2000 + int.Parse(texto.Substring(3, 2));

            return anio < hoy.Year || (anio == hoy.Year && mes < hoy.Month);
        }

        public bool PagoAprobado()
        {
            return NumeroLimpio.Length >= 4 && !NumeroLimpio.EndsWith("0000");
        }

        public void RegistrarPago(PagoCompra pago)
        {
            pagos.Add(pago);

            if (pago.estado == "APROBADO")
            {
                estado = "PAGADA";
            }
        }

        private static bool SoloDigitos(string texto)
        {
            foreach (var caracter in texto)
            {
                if (caracter < '0' || caracter > '9')
                {
                    return false;
                }
            }

            return true;
        }
    }

    public class CompraMetadata
    {
        [Key]
        [ValidateNever]
        public string _id { get; set; } = default!;

        [ValidateNever]
        public string reservaId { get; set; } = default!;

        [ValidateNever]
        public string moneda { get; set; } = default!;

        [ValidateNever]
        public string estado { get; set; } = default!;

        [ValidateNever]
        public string claveIdempotencia { get; set; } = default!;

        [Required(ErrorMessage = "Elige el tipo de tarjeta.")]
        [Display(Name = "Tipo de tarjeta")]
        public string? metodoPago { get; set; }

        [Required(ErrorMessage = "Elige la marca de la tarjeta.")]
        [Display(Name = "Marca de la tarjeta")]
        public string? marcaTarjeta { get; set; }

        [Required(ErrorMessage = "El número de tarjeta es obligatorio.")]
        [RegularExpression("^[0-9 ]{13,23}$", ErrorMessage = "El número de tarjeta solo puede tener números.")]
        [Display(Name = "Número de tarjeta")]
        public string? numeroTarjeta { get; set; }

        [Required(ErrorMessage = "El nombre del titular es obligatorio.")]
        [StringLength(100, ErrorMessage = "El nombre del titular debe tener entre 2 y 100 caracteres.", MinimumLength = 2)]
        [RegularExpression("^[A-Za-zÁÉÍÓÚáéíóúÑñÜü ]+$", ErrorMessage = "Usa solo letras y espacios.")]
        [Display(Name = "Nombre del titular")]
        public string? nombreTitular { get; set; }

        [Required(ErrorMessage = "El vencimiento es obligatorio.")]
        [RegularExpression("^(0[1-9]|1[0-2])/[0-9]{2}$", ErrorMessage = "Usa el formato MM/AA.")]
        [Display(Name = "Vencimiento")]
        public string? vencimiento { get; set; }

        [Required(ErrorMessage = "El código de seguridad es obligatorio.")]
        [RegularExpression("^[0-9]{3,4}$", ErrorMessage = "El código debe tener 3 o 4 dígitos.")]
        [Display(Name = "Código de seguridad")]
        public string? codigoSeguridad { get; set; }
    }
}
