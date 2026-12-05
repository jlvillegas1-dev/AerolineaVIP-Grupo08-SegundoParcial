# Aerolínea VIP · Grupo 08 · Segundo Parcial

Sistema web monolítico para la compra, reserva y administración de pasajes de una aerolínea VIP con tres aeronaves Embraer Phenom 300E de 7 asientos.

- **Integrantes:** Carlos Andrés Carrasco Novoa · Joselin Liseth Villegas Chicaiza
- **Asignatura:** Desarrollo Web para Integración de Tecnologías (NRC 36638) · ESPE
- **Docente:** Ing. Juan Fernando Galarraga Hurtado
- **Versión entregada:** Segunda Entrega — Segundo Parcial · 5 de diciembre de 2026

## Tecnologías

- ASP.NET Core 9 MVC con vistas Razor y controladores asíncronos (async/await)
- Bootstrap 5 y jQuery (el JavaScript de cada pantalla está en `wwwroot/js`)
- ASP.NET Core Identity con Entity Framework Core sobre SQL Server (usuarios, roles y permisos)
- MongoDB con MongoDB.Driver (datos de la aerolínea)
- Inicio de sesión con cuentas de Microsoft y Google

## Bases de datos

| Base | Motor | Contenido | Script |
|---|---|---|---|
| `AerolineaVIP_Identity` | SQL Server | Usuarios, roles y permisos de ASP.NET Core Identity | `database/Core_AerolineaVipIdentity.sql` |
| `AerolineaVIP_MongoBD` | MongoDB | 11 colecciones: catálogos, aeropuertos, rutas, aeronaves, vuelos, pasajeros, itinerarios, reservas, asignaciones, compras y datos del emisor | `database/01_Estructura_AerolineaVIP_Mongo.js` y `database/02_Datos_AerolineaVIP_Mongo.js` |

## Cómo ejecutar el proyecto

1. **Requisitos.** Visual Studio 2022 con el SDK de .NET 9, SQL Server con SQL Server Management Studio (SSMS) y MongoDB en el puerto local 27017, con `mongosh` o MongoDB Compass.
2. **SQL Server.** Abra `database/Core_AerolineaVipIdentity.sql` en SSMS y ejecútelo con F5. Crea la base `AerolineaVIP_Identity` con los roles, los usuarios de prueba y los permisos. Si la base ya existe, el script la elimina y la vuelve a crear.
3. **MongoDB.** Desde la carpeta `database`, ejecute en este orden:
   ```
   mongosh --file 01_Estructura_AerolineaVIP_Mongo.js
   mongosh --file 02_Datos_AerolineaVIP_Mongo.js
   ```
   También puede pegar el contenido de cada archivo en la pestaña mongosh de MongoDB Compass. El primer script elimina la base `AerolineaVIP_MongoBD` si ya existe.
4. **Conexiones.** `MoldeMVC_Core/appsettings.json` usa la instancia local de SQL Server (`Server=.`) con autenticación de SQL Server, y MongoDB en `mongodb://localhost:27017`. Si su instalación es distinta, ajuste `ConnectionStrings:DefaultConnection` y `MongoDb:ConnectionString`.
5. **Inicio de sesión con Microsoft y Google (opcional).** Los identificadores y secretos no se guardan en el repositorio. En Visual Studio, haga clic derecho en el proyecto `MoldeMVC_Core` → *Administrar secretos de usuario* y agregue:
   ```json
   {
     "MicrosoftClientId": "...",
     "MicrosoftSecretId": "...",
     "GoogleClientId": "...",
     "GoogleSecretId": "..."
   }
   ```
   La aplicación usa las URI de redirección `https://localhost:7017/signin-microsoft` y `https://localhost:7017/signin-google`. Sin estos valores, el resto del sistema funciona con los usuarios locales.
6. **Ejecutar.** Abra `MoldeMVC_Core.slnx`, compile y ejecute con F5 (perfil `https`, en `https://localhost:7017`). Al iniciar, la aplicación aplica la migración de Identity si falta y crea por código los roles y los cinco usuarios base si no existen.
7. **Generar vuelos.** Los vuelos de los datos de ejemplo son del 12 de octubre al 8 de noviembre de 2026. Para tener vuelos a la venta, ingrese como `Administrador` → *Vuelos e itinerarios* → *Generar vuelos*. La fecha inicial debe tener al menos 7 días de anticipación y el rango no puede superar 92 días.

## Usuarios de prueba

Todos los usuarios usan la contraseña `Aerolinea2026*`.

| Usuario | Rol | Qué puede hacer |
|---|---|---|
| `Superusuario` | Superusuario | Acceso total: roles y permisos, usuarios, vuelos, aeronaves, reportes y todos los módulos |
| `Administrador` | Administrador | Panel con indicadores, vuelos e itinerarios (incluye generar vuelos), aeronaves, usuarios (crear, editar, eliminar y asignar roles), pasajeros y reservas, reportes y el mantenimiento de los 9 módulos |
| `Counter` | Counter | Consultar reservas, asistir el check-in, registrar el pago de una reserva pendiente y ver reportes; en los módulos solo tiene el permiso Ver |
| `Cliente` | Cliente | Buscar vuelos, reservar, pagar, cancelar sus reservas y ver sus boletos y comprobantes |
| `Pasajero` | Pasajero | Ver los boletos emitidos a su cédula y hacer su check-in |
| `mariana.cevallos`, `carlos.andrade`, `diego.zambrano`, `gabriela.herrera`, `luis.mendoza` | Cliente | Dueños de las reservas de los datos de ejemplo |

En el registro público se elige el rol **Cliente** (compra pasajes) o **Pasajero** (ve los boletos emitidos a su cédula y hace su check-in) y se ingresa la cédula. También se puede crear la cuenta con Microsoft o Google.

## Flujo principal

1. **Buscar vuelo.** Elija origen, destino, fecha y número de pasajeros (1 a 7). El calendario solo habilita los días con vuelos:
   - Quito – Guayaquil: martes, jueves y sábado.
   - Quito – Manta: lunes, miércoles y viernes.
   - Quito – Galápagos: domingo, con escala en Guayaquil.
2. **Resultados y disponibilidad.** Elija un vuelo directo o el itinerario a Galápagos y revise el mapa de asientos.
3. **Seleccionar asientos.** Inicie sesión como cliente y elija un asiento por pasajero en cada tramo. Al confirmar, el servidor vuelve a revisar la disponibilidad; si otra reserva tomó el mismo asiento al mismo tiempo, se queda la primera y se pide elegir otro asiento.
4. **Datos de los pasajeros.** Cédula o pasaporte, nombres, apellidos y datos de contacto.
5. **Confirmar.** *Confirmar reserva* deja la reserva PENDIENTE durante 60 minutos; si no se paga, expira y los asientos se liberan. *Confirmar y pagar* lleva directamente al pago.
6. **Pagar.** Complete los datos de la tarjeta (vencimiento MM/AA). Con el pago aprobado, la reserva pasa a CONFIRMADA y se emiten la confirmación y el comprobante de venta.
7. **Check-in.** Disponible desde 48 horas antes de la salida hasta la hora del vuelo, con el código de reserva (RV + 8 dígitos) y el documento del pasajero. Al completarlo se emite el pase de abordar.
8. **Mis boletos y Comprobantes.** Consulta de los boletos con su asiento, de los comprobantes de compra y de los pases de abordar (comprobantes de check-in).

## Datos para probar

- **Tarjeta Visa:** `4111111111111111`, vencimiento `12/28`, código de seguridad `123`. Una tarjeta que termina en `0000` es rechazada.
- **Cédulas válidas para pasajeros nuevos:** `1723450001`, `0912340007`, `1309870002`.

## Estructura del repositorio

| Carpeta o archivo | Contenido |
|---|---|
| `MoldeMVC_Core.slnx` | Solución de Visual Studio |
| `MoldeMVC_Core/Controllers/` | Controladores MVC asíncronos, uno por módulo |
| `MoldeMVC_Core/Models/` | Clases de MongoDB (`X.cs`) y sus clases parciales con validaciones y reglas de negocio (`X_PARTIAL.cs`) |
| `MoldeMVC_Core/Views/` | Vistas Razor agrupadas por controlador |
| `MoldeMVC_Core/Areas/Identity/` | Páginas de inicio de sesión, registro y cuenta |
| `MoldeMVC_Core/Data/` | Contexto de Identity (SQL Server) con su migración y contexto de MongoDB |
| `MoldeMVC_Core/Filters/` y `MoldeMVC_Core/Services/` | Filtro `[AutorizarPermiso]` y servicio de permisos |
| `MoldeMVC_Core/Roles/` | Creación por código de los roles y usuarios iniciales (`RolesUsuarios.cs`) |
| `MoldeMVC_Core/wwwroot/` | Estilos (`css/`), scripts de cada pantalla (`js/`) y librerías del cliente (`lib/`) |
| `database/` | Scripts de SQL Server y MongoDB |
