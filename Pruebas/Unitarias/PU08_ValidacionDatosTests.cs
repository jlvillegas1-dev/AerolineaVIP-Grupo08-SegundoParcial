using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using MongoDB.Driver;
using MoldeMVC_Core.Controllers;
using MoldeMVC_Core.Data;
using MoldeMVC_Core.Models;

namespace Pruebas.Unitarias
{
    // PU-08 · Validación de datos: con campos obligatorios ausentes se informa el error
    // y la operación inválida no se guarda
    public class PU08_ValidacionDatosTests
    {
        [Fact(DisplayName = "PU-08 · Aeropuerto sin nombre ni localidad: se informa y no se guarda")]
        public async Task AeropuertoIncompleto_NoSeGuarda()
        {
            // Base inexistente a propósito: si la acción intentara guardar, la prueba fallaría
            var sinConexion = new MongoClient("mongodb://localhost:1/?serverSelectionTimeoutMS=2000");
            var controlador = new AeropuertoController(
                new AerolineaMongoContext(sinConexion.GetDatabase("SinConexion")),
                NullLogger<AeropuertoController>.Instance);
            Entorno.ActivarValidacion(controlador);

            var aeropuerto = new Aeropuerto
            {
                codigoIATA = "LOH",
                nombre = "",
                localidad = "",
                activo = true
            };
            controlador.TryValidateModel(aeropuerto);

            var resultado = await controlador.Create(aeropuerto);

            Assert.IsType<ViewResult>(resultado);
            Assert.False(controlador.ModelState.IsValid);
            Assert.Contains("Ingrese el nombre.", Entorno.Errores(controlador.ModelState, "nombre"));
            Assert.Contains("Ingrese la localidad.", Entorno.Errores(controlador.ModelState, "localidad"));
        }

        [Fact(DisplayName = "PU-08 · Pasajero sin documento ni nombres: se informa cada campo")]
        public void PasajeroIncompleto_InformaLosErrores()
        {
            var estado = Entorno.Validar(Datos.NuevoPasajero("", "Pérez", ""));

            Assert.False(estado.IsValid);
            Assert.Contains("Ingrese el número de documento.", Entorno.Errores(estado, "numeroDocumento"));
            Assert.Contains("Ingrese los nombres.", Entorno.Errores(estado, "nombres"));
        }

        [Fact(DisplayName = "PU-08 · Control: un pasajero completo no tiene errores")]
        public void PasajeroCompleto_EsValido()
        {
            var estado = Entorno.Validar(Datos.NuevoPasajero("Ana María", "Pérez Loor", "1710034065"));

            Assert.True(estado.IsValid);
        }
    }
}
