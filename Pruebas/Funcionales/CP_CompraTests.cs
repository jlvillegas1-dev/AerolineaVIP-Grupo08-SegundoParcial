using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using MongoDB.Driver;
using MoldeMVC_Core.Controllers;
using MoldeMVC_Core.Models;

namespace Pruebas.Funcionales
{
    // CP-017, CP-018, CP-022 y CP-028 · Compra, pago simulado y comprobantes
    [Collection("Base de datos")]
    public class CP_CompraTests
    {
        // Marca VISA del catálogo: 16 dígitos y código de seguridad de 3
        private static readonly Catalogo Visa = new Catalogo
        {
            _id = "marca-visa",
            tipo = "MarcaTarjeta",
            codigo = "VISA",
            descripcion = "Visa",
            longitudNumero = 16,
            longitudCodigoSeguridad = 3,
            activa = true
        };

        private static Compra Formulario(string numeroTarjeta)
        {
            return new Compra
            {
                reservaId = "reserva-1",
                estado = "PENDIENTE",
                moneda = "USD",
                claveIdempotencia = "clave-de-prueba",
                metodoPago = "TARJETA_CREDITO",
                marcaTarjeta = "VISA",
                numeroTarjeta = numeroTarjeta,
                nombreTitular = "ANA PEREZ",
                vencimiento = "12/30",
                codigoSeguridad = "123"
            };
        }

        [Fact(DisplayName = "CP-017 · Pago aprobado: la compra queda pagada y la reserva confirmada")]
        [Trait("Prioridad", "Crítica")]
        public void CP017_PagoAprobado()
        {
            var compra = Formulario("4111 1111 1111 1111");
            var reserva = new Reserva { codigoReserva = "RV00000123", estado = "PENDIENTE" };

            Assert.True(compra.NumeroValidoParaMarca(Visa));
            Assert.True(compra.CodigoValidoParaMarca(Visa));
            Assert.False(compra.TarjetaVencida(new DateTime(2026, 12, 5)));
            Assert.True(compra.PagoAprobado());

            compra.RegistrarPago(new PagoCompra { estado = "APROBADO", importe = 900m });

            Assert.Equal("PAGADA", compra.estado);
            Assert.True(compra.EstaPagada);
            Assert.True(reserva.CambiarEstado("CONFIRMADA"));
        }

        [Fact(DisplayName = "CP-018 · Pago rechazado (tarjeta terminada en 0000): no queda pagada")]
        [Trait("Prioridad", "Crítica")]
        public void CP018_PagoRechazado()
        {
            var compra = Formulario("4111 1111 1111 0000");

            Assert.False(compra.PagoAprobado());

            compra.RegistrarPago(new PagoCompra { estado = "RECHAZADO", importe = 900m });

            Assert.Equal("PENDIENTE", compra.estado);
            Assert.False(compra.EstaPagada);
            Assert.Single(compra.pagos);
        }

        [Fact(DisplayName = "CP-018 · Tarjeta vencida: se detecta antes de cobrar")]
        [Trait("Prioridad", "Crítica")]
        public void CP018_TarjetaVencida()
        {
            var compra = Formulario("4111 1111 1111 1111");
            compra.vencimiento = "01/26";

            Assert.True(compra.TarjetaVencida(new DateTime(2026, 12, 5)));
        }

        [Fact(DisplayName = "CP-022 · El cliente abre su comprobante CNF-000001 con su estado")]
        [Trait("Prioridad", "Alta")]
        public async Task CP022_ComprobantePropio()
        {
            await using var alcance = Entorno.Identidad.CreateAsyncScope();
            var controlador = new ComprobanteController(Entorno.ContextoMongo(),
                alcance.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>());
            Entorno.IniciarSesion(controlador, Entorno.IdMariana, "Cliente");

            await controlador.Index("CNF-000001", false);

            var comprobante = Assert.IsType<ComprobanteCompra>(controlador.ViewData["Comprobante"]);
            Assert.Equal("CNF-000001", comprobante.numero);
            Assert.Contains(comprobante.estado, new[] { "EMITIDO", "ANULADO" });
        }

        [Fact(DisplayName = "CP-022 · Otro cliente no puede ver ese comprobante")]
        [Trait("Prioridad", "Alta")]
        public async Task CP022_ComprobanteAjeno()
        {
            await using var alcance = Entorno.Identidad.CreateAsyncScope();
            var controlador = new ComprobanteController(Entorno.ContextoMongo(),
                alcance.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>());
            Entorno.IniciarSesion(controlador, Entorno.IdCarlos, "Cliente");

            await controlador.Index("CNF-000001", false);

            Assert.Null(controlador.ViewData["Comprobante"]);
            Assert.Contains("No se encontró", controlador.ViewData["Mensaje"] as string ?? "");
        }

        [Fact(DisplayName = "CP-028 · Repetir el pago de una reserva ya pagada no duplica el cobro")]
        [Trait("Prioridad", "Crítica")]
        public async Task CP028_PagoRepetido()
        {
            var contexto = Entorno.ContextoMongo();
            var pagadas = await contexto.Compras.Find(c => c.estado == "PAGADA").ToListAsync();
            var reservaIds = pagadas.Select(c => c.reservaId).ToList();
            var reserva = await contexto.Reservas
                .Find(r => reservaIds.Contains(r._id) && r.estado == "CONFIRMADA")
                .FirstOrDefaultAsync();

            Assert.True(reserva != null, "No hay reservas confirmadas con una compra pagada.");

            var compra = pagadas.First(c => c.reservaId == reserva._id);
            var pagosAntes = compra.pagos.Count;

            await using var alcance = Entorno.Identidad.CreateAsyncScope();
            var controlador = new CompraController(contexto,
                alcance.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>(),
                NullLogger<CompraController>.Instance);
            Entorno.IniciarSesion(controlador, reserva.usuarioId, "Cliente");

            var formulario = Formulario("4111 1111 1111 1111");
            formulario.claveIdempotencia = compra.claveIdempotencia;
            var resultado = await controlador.Pagar(reserva._id, formulario);

            var redireccion = Assert.IsType<RedirectToActionResult>(resultado);
            Assert.Equal("Confirmacion", redireccion.ActionName);

            var despues = await contexto.Compras.Find(c => c._id == compra._id).FirstAsync();
            Assert.Equal(pagosAntes, despues.pagos.Count);
            Assert.Equal("PAGADA", despues.estado);
        }
    }
}
