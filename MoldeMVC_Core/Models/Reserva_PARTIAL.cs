using System.ComponentModel.DataAnnotations;
using System.Globalization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;
using MongoDB.Bson.Serialization.Attributes;

namespace MoldeMVC_Core.Models
{
    [ModelMetadataType(typeof(ReservaMetadata))]
    public partial class Reserva
    {
        // ---------- CAMPOS DEL FORMULARIO (no se guardan en MongoDB) ----------
        [BsonIgnore]
        public string? opcionId { get; set; }

        [BsonIgnore]
        public int? cantidadPasajeros { get; set; }

        [BsonIgnore]
        public List<int> asientosElegidos { get; set; } = new();

        [BsonIgnore]
        public List<Pasajero> pasajeros { get; set; } = new();

        [BsonIgnore]
        public bool aceptaCondiciones { get; set; }

        // ---------- LOGICA DE NEGOCIO (calculos) ----------
        [ValidateNever]
        public string CodigoTexto => string.IsNullOrEmpty(codigoReserva) ? "Sin codigo" : codigoReserva;

        [ValidateNever]
        public string FechaTexto => fechaCreacion.ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture);

        [ValidateNever]
        public string ExpiraTexto => fechaExpiracion == null ? "No expira" : fechaExpiracion.Value.ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture);

        [ValidateNever]
        public bool Vencida => estado == "PENDIENTE" && fechaExpiracion != null && fechaExpiracion < DateTime.Now;

        [ValidateNever]
        public int Cantidad => cantidadPasajeros ?? 0;

        [BsonIgnore, ValidateNever]
        public List<Vuelo> VuelosReserva { get; set; } = new();

        [BsonIgnore, ValidateNever]
        public int PasajerosReserva { get; set; }

        // ---------- REGLAS DE NEGOCIO ----------
        public const int MinutosReservaPendiente = 60;

        public static bool CantidadPasajerosValida(int cantidad)
        {
            return cantidad >= 1 && cantidad <= Vuelo.CapacidadMaxima;
        }

        public static bool TransicionPermitida(string estadoActual, string estadoNuevo)
        {
            if (estadoActual == estadoNuevo)
            {
                return true;
            }

            if (estadoActual == "PENDIENTE")
            {
                return estadoNuevo == "CONFIRMADA" || estadoNuevo == "CANCELADA" || estadoNuevo == "EXPIRADA";
            }

            if (estadoActual == "CONFIRMADA")
            {
                return estadoNuevo == "CANCELADA";
            }

            return false;
        }

        public bool CambiarEstado(string estadoNuevo)
        {
            if (!TransicionPermitida(estado, estadoNuevo))
            {
                return false;
            }

            estado = estadoNuevo;

            if (estado == "CONFIRMADA" || estado == "CANCELADA")
            {
                fechaExpiracion = null;
            }

            return true;
        }

        public bool MotivoCancelacionValido()
        {
            var texto = (motivoCancelacion ?? "").Trim();

            return texto.Length >= 10 && texto.Length <= 300;
        }

        public List<string> ErroresCancelacion(List<Asignacion> asignaciones, Dictionary<string, Vuelo> vuelos, DateTime ahora)
        {
            var errores = new List<string>();

            if (!TransicionPermitida(estado, "CANCELADA") || estado == "CANCELADA")
            {
                errores.Add("La reserva " + codigoReserva + " no se puede cancelar porque está " + estado.ToLower() + ".");
            }

            if (asignaciones.Any(a => vuelos.ContainsKey(a.vueloId) && vuelos[a.vueloId].Salida <= ahora))
            {
                errores.Add("No se puede cancelar una reserva cuyo vuelo ya salió.");
            }

            if (asignaciones.Any(a => a.CheckInCompletado))
            {
                errores.Add("No se puede cancelar una reserva con check-in realizado.");
            }

            return errores;
        }

        public List<string> ErroresAsientos(List<Vuelo> vuelos, List<Aeronave> aeronaves, List<Asignacion> asignacionesQueOcupan)
        {
            var errores = new List<string>();

            if (!CantidadPasajerosValida(Cantidad))
            {
                errores.Add("La cantidad de pasajeros debe estar entre 1 y 7.");
                return errores;
            }

            if (asientosElegidos.Count != vuelos.Count * Cantidad)
            {
                errores.Add("Falta asignar asiento a uno de los pasajeros.");
                return errores;
            }

            var posicion = 0;
            var usados = new List<string>();

            foreach (var numero in asientosElegidos)
            {
                var tramo = posicion / Cantidad + 1;
                var vuelo = vuelos[tramo - 1];
                var aeronaveId = vuelo.aeronave == null ? "" : vuelo.aeronave.aeronaveId;
                var aeronave = aeronaves.FirstOrDefault(a => a._id == aeronaveId);
                var clave = vuelo._id + "-" + numero;

                if (aeronave == null || !aeronave.AsientoValido(numero))
                {
                    errores.Add("El asiento " + numero + " no existe en la aeronave del tramo " + tramo + ".");
                }
                else if (usados.Contains(clave))
                {
                    errores.Add("El asiento " + aeronave.CodigoAsiento(numero) + " del tramo " + tramo + " está elegido para dos pasajeros.");
                }
                else if (asignacionesQueOcupan.Any(a => a.vueloId == vuelo._id && a.numeroAsiento == numero))
                {
                    errores.Add("El asiento " + aeronave.CodigoAsiento(numero) + " del tramo " + tramo + " ya no está disponible. Elija otro asiento.");
                }

                usados.Add(clave);
                posicion++;
            }

            return errores;
        }

        public int AsientoDe(int tramo, int pasajero)
        {
            var posicion = (tramo - 1) * Cantidad + (pasajero - 1);

            if (posicion < 0 || posicion >= asientosElegidos.Count)
            {
                return 0;
            }

            return asientosElegidos[posicion];
        }

        public List<string> NombresPasajeros()
        {
            var cantidad = CantidadPasajerosValida(Cantidad) ? Cantidad : 0;

            return Enumerable.Range(1, cantidad)
                .Select(numero => numero <= pasajeros.Count && !string.IsNullOrEmpty(pasajeros[numero - 1].nombres)
                    ? pasajeros[numero - 1].NombreCompleto
                    : "Pasajero " + numero)
                .ToList();
        }

        public List<Vuelo> VuelosSinCupo(List<Vuelo> vuelos)
        {
            return vuelos.Where(v => (v.AsientosDisponibles ?? 0) < Cantidad).ToList();
        }

        public void CalcularDetalle(List<Asignacion> asignaciones, Dictionary<string, Vuelo> vuelos)
        {
            var asignacionesReserva = asignaciones.Where(a => a.reservaId == _id).ToList();

            VuelosReserva = asignacionesReserva
                .Select(a => a.vueloId)
                .Distinct()
                .Where(v => vuelos.ContainsKey(v))
                .Select(v => vuelos[v])
                .OrderBy(v => v.Salida)
                .ToList();

            PasajerosReserva = asignacionesReserva
                .Select(a => a.pasajeroId)
                .Distinct()
                .Count();
        }

        public bool DocumentoRepetido(Pasajero pasajero)
        {
            return pasajeros.Count(p => p.tipoDocumento != null && pasajero.tipoDocumento != null
                && p.tipoDocumento.codigo == pasajero.tipoDocumento.codigo
                && p.numeroDocumento == pasajero.numeroDocumento) > 1;
        }

        public static decimal Total(List<Vuelo> vuelos, int cantidad)
        {
            decimal total = 0;

            foreach (var vuelo in vuelos)
            {
                total += vuelo.ruta.tarifaReferencial;
            }

            return total * cantidad;
        }
    }

    public class ReservaMetadata
    {
        [Key]
        [ValidateNever]
        public string _id { get; set; } = default!;

        [Display(Name = "Código de reserva")]
        public string? codigoReserva { get; set; }

        [Required(ErrorMessage = "Seleccione el usuario.")]
        [Display(Name = "Usuario")]
        public string usuarioId { get; set; } = default!;

        [Display(Name = "Fecha de creación")]
        public DateTime fechaCreacion { get; set; }

        [Display(Name = "Fecha de expiración")]
        public DateTime? fechaExpiracion { get; set; }

        [Required(ErrorMessage = "Seleccione el estado.")]
        [Display(Name = "Estado")]
        public string estado { get; set; } = default!;

        [StringLength(300, ErrorMessage = "El motivo debe tener entre 10 y 300 caracteres.", MinimumLength = 10)]
        [Display(Name = "Motivo de cancelación")]
        public string? motivoCancelacion { get; set; }

        [Range(1, 7, ErrorMessage = "La cantidad de pasajeros debe estar entre 1 y 7.")]
        [Display(Name = "Pasajeros")]
        public int? cantidadPasajeros { get; set; }

        [Required(ErrorMessage = "Debes aceptar las condiciones de la reserva.")]
        [Display(Name = "Acepto las condiciones de la reserva")]
        public bool aceptaCondiciones { get; set; }
    }
}
