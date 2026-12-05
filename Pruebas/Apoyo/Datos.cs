using MoldeMVC_Core.Models;

namespace Pruebas
{
    // Datos de prueba del enunciado (13.7.1): Phenom 300E de 7 asientos, rutas de
    // Guayaquil, Manta y Galápagos, y pasajeros ficticios
    public static class Datos
    {
        public static Aeronave NuevaAeronave(string id)
        {
            var codigos = new[] { "1D", "2D", "2I", "3D", "3I", "4D", "4I" };

            return new Aeronave
            {
                _id = id,
                idSql = 1,
                matricula = "AV-01",
                estado = "DISPONIBLE",
                modelo = new ModeloAeronave
                {
                    idSql = 1,
                    fabricante = "Embraer",
                    nombre = "Phenom 300E",
                    capacidadAsientos = 7
                },
                asientos = codigos.Select((codigo, indice) => new AsientoAeronave
                {
                    numeroAsiento = indice + 1,
                    codigo = codigo,
                    fila = int.Parse(codigo.Substring(0, 1)),
                    lado = codigo.Substring(1, 1),
                    ubicacion = "Ventanilla"
                }).ToList()
            };
        }

        public static Vuelo NuevoTramo(string origen, string destino, DateTime fecha,
            string salida, string llegada)
        {
            return new Vuelo
            {
                _id = origen + "-" + destino + "-" + fecha.ToString("yyyyMMdd")
                    + "-" + salida.Substring(0, 2),
                idSql = 1,
                fechaOperacion = fecha,
                estado = "PROGRAMADO",
                ruta = new RutaVuelo
                {
                    rutaId = "ruta-" + origen + "-" + destino,
                    tarifaReferencial = origen == "GPS" || destino == "GPS" ? 650m : 450m,
                    origen = Lugar(origen),
                    destino = Lugar(destino)
                },
                frecuencia = new FrecuenciaVuelo
                {
                    idSql = 1,
                    diaSemana = Vuelo.DiaSemana(fecha),
                    horaSalida = salida,
                    horaLlegada = llegada
                },
                aeronave = new AeronaveVuelo
                {
                    aeronaveId = "aeronave-1",
                    matricula = "AV-01",
                    modelo = "Phenom 300E",
                    fabricante = "Embraer",
                    capacidadAsientos = 7
                }
            };
        }

        // Quito → Guayaquil → Galápagos → Guayaquil → Quito, los domingos
        public static List<Vuelo> VuelosGalapagos(DateTime domingo)
        {
            return new List<Vuelo>
            {
                NuevoTramo("UIO", "GYE", domingo, "09:00:00", "10:00:00"),
                NuevoTramo("GYE", "GPS", domingo, "11:00:00", "13:00:00"),
                NuevoTramo("GPS", "GYE", domingo, "15:00:00", "17:00:00"),
                NuevoTramo("GYE", "UIO", domingo, "18:00:00", "19:00:00")
            };
        }

        public static Asignacion NuevaAsignacion(string id, string vueloId, int asiento, string estado)
        {
            return new Asignacion
            {
                _id = id,
                idSql = 1,
                reservaId = "reserva-1",
                pasajeroId = "pasajero-" + asiento,
                vueloId = vueloId,
                numeroAsiento = asiento,
                importeTramo = 450m,
                estado = estado,
                fechaAsignacion = new DateTime(2026, 12, 1, 10, 0, 0)
            };
        }

        public static Pasajero NuevoPasajero(string nombres, string apellidos, string cedula)
        {
            return new Pasajero
            {
                _id = "pasajero-1",
                idSql = 1,
                tipoDocumento = new TipoDocumento { codigo = "CED", descripcion = "Cédula" },
                numeroDocumento = cedula,
                nombres = nombres,
                apellidos = apellidos,
                fechaRegistro = new DateTime(2026, 12, 1, 10, 0, 0)
            };
        }

        private static AeropuertoResumen Lugar(string codigo)
        {
            var localidades = new Dictionary<string, string>
            {
                ["UIO"] = "Quito",
                ["GYE"] = "Guayaquil",
                ["MEC"] = "Manta",
                ["GPS"] = "Galápagos"
            };

            return new AeropuertoResumen
            {
                aeropuertoId = "aeropuerto-" + codigo,
                codigoIATA = codigo,
                nombre = "Aeropuerto de " + localidades[codigo],
                localidad = localidades[codigo]
            };
        }
    }
}
