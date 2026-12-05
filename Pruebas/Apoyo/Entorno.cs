using System.Reflection;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using MongoDB.Driver;
using MoldeMVC_Core.Data;
using MoldeMVC_Core.Models;

namespace Pruebas
{
    // Conexiones y utilidades que comparten todas las pruebas
    public static class Entorno
    {
        // Contraseña de los usuarios de prueba (README del proyecto)
        public const string Clave = "Aerolinea2026*";

        // Clientes dueños de las reservas de ejemplo (Core_AerolineaVipIdentity.sql)
        public const string IdMariana = "7c1e4a20-0001-4b6e-9a01-000000000001";
        public const string IdCarlos = "7c1e4a20-0002-4b6e-9a01-000000000002";

        private static readonly Lazy<ServiceProvider> identidad = new Lazy<ServiceProvider>(CrearIdentidad);

        public static ServiceProvider Identidad => identidad.Value;

        // Lee la configuración del sistema (appsettings de MoldeMVC_Core) y los secretos de usuario
        public static IConfiguration Configuracion()
        {
            var carpetaSistema = Path.GetFullPath(
                Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "MoldeMVC_Core"));

            return new ConfigurationBuilder()
                .AddJsonFile(Path.Combine(AppContext.BaseDirectory, "appsettings.json"), optional: true)
                .AddJsonFile(Path.Combine(carpetaSistema, "appsettings.json"), optional: true)
                .AddJsonFile(Path.Combine(carpetaSistema, "appsettings.Development.json"), optional: true)
                .AddUserSecrets(typeof(Vuelo).Assembly, optional: true)
                .Build();
        }

        // Base AerolineaVIP_MongoBD (las mismas claves MongoDb que usa Program.cs)
        public static AerolineaMongoContext ContextoMongo()
        {
            var configuracion = Configuracion();
            var cadena = configuracion["MongoDb:ConnectionString"];
            var ajustes = MongoClientSettings.FromConnectionString(cadena);
            ajustes.ServerSelectionTimeout = TimeSpan.FromSeconds(5);
            var cliente = new MongoClient(ajustes);

            return new AerolineaMongoContext(cliente.GetDatabase(configuracion["MongoDb:DatabaseName"]));
        }

        // Base AerolineaVIP_Identity (SQL Server) con las mismas reglas de Identity de Program.cs
        private static ServiceProvider CrearIdentidad()
        {
            var cadena = Configuracion().GetConnectionString("DefaultConnection");
            var servicios = new ServiceCollection();

            servicios.AddLogging();
            servicios.AddDbContext<ApplicationDbContext>(opciones => opciones.UseSqlServer(cadena));
            servicios.AddIdentity<IdentityUser, IdentityRole>(opciones =>
            {
                opciones.Password.RequireDigit = true;
                opciones.Password.RequireLowercase = true;
                opciones.Password.RequireUppercase = true;
                opciones.Password.RequireNonAlphanumeric = true;
                opciones.Password.RequiredLength = 8;
                opciones.SignIn.RequireConfirmedAccount = false;
                opciones.User.RequireUniqueEmail = true;
            })
            .AddEntityFrameworkStores<ApplicationDbContext>();

            return servicios.BuildServiceProvider();
        }

        // Usuario con sesión iniciada y un rol
        public static ClaimsPrincipal Usuario(string usuarioId, string rol)
        {
            var datos = new List<Claim>
            {
                new Claim(ClaimTypes.NameIdentifier, usuarioId),
                new Claim(ClaimTypes.Name, usuarioId),
                new Claim(ClaimTypes.Role, rol)
            };

            return new ClaimsPrincipal(new ClaimsIdentity(datos, "Pruebas"));
        }

        public static void IniciarSesion(Controller controlador, string usuarioId, string rol)
        {
            controlador.ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext { User = Usuario(usuarioId, rol) }
            };
        }

        // Activa la misma validación del servidor que usa MVC (Data Annotations y [ModelMetadataType])
        public static void ActivarValidacion(Controller controlador)
        {
            var servicios = new ServiceCollection();
            servicios.AddLogging();
            servicios.AddMvcCore().AddDataAnnotations();

            controlador.ObjectValidator = servicios.BuildServiceProvider()
                .GetRequiredService<IObjectModelValidator>();
        }

        public static ModelStateDictionary Validar(object modelo)
        {
            var controlador = new ControladorDeValidacion();
            ActivarValidacion(controlador);
            controlador.TryValidateModel(modelo);

            return controlador.ModelState;
        }

        public static List<string> Errores(ModelStateDictionary estado, string campo)
        {
            var entrada = estado[campo];

            return entrada == null
                ? new List<string>()
                : entrada.Errors.Select(e => e.ErrorMessage).ToList();
        }

        // Evalúa los [Authorize(Roles = ...)] del controlador (y de la acción) para un rol
        public static async Task<bool> PuedeEntrarAsync(string rol, Type controlador, string? accion = null)
        {
            var servicios = new ServiceCollection();
            servicios.AddLogging();
            servicios.AddAuthorizationCore();
            var proveedor = servicios.BuildServiceProvider();

            var reglas = new List<IAuthorizeData>();
            reglas.AddRange(controlador.GetCustomAttributes<AuthorizeAttribute>(true));

            if (accion != null)
            {
                reglas.AddRange(controlador.GetMethods()
                    .Where(m => m.Name == accion)
                    .SelectMany(m => m.GetCustomAttributes<AuthorizeAttribute>(true)));
            }

            var politica = await AuthorizationPolicy.CombineAsync(
                proveedor.GetRequiredService<IAuthorizationPolicyProvider>(), reglas);

            if (politica == null)
            {
                return true;
            }

            var resultado = await proveedor.GetRequiredService<IAuthorizationService>()
                .AuthorizeAsync(Usuario("usuario-de-prueba", rol), null, politica);

            return resultado.Succeeded;
        }

        private class ControladorDeValidacion : Controller
        {
        }
    }
}
