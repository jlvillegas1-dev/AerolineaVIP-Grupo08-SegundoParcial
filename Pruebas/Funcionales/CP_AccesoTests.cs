using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using MoldeMVC_Core.Controllers;
using MoldeMVC_Core.Services;

namespace Pruebas.Funcionales
{
    // CP-004, CP-023 y CP-024 · Acceso por rol ([Authorize]) y por permiso (ServicioPermisos)
    [Collection("Base de datos")]
    public class CP_AccesoTests
    {
        // Consulta los permisos reales del usuario y de su rol en AerolineaVIP_Identity
        private static async Task<bool> TienePermisoAsync(string usuario, string rol,
            string modulo, string accion)
        {
            await using var alcance = Entorno.Identidad.CreateAsyncScope();
            var usuarios = alcance.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();
            var roles = alcance.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();

            var cuenta = await usuarios.FindByNameAsync(usuario);
            Assert.NotNull(cuenta);

            var servicio = new ServicioPermisos(usuarios, roles, NullLogger<ServicioPermisos>.Instance);

            return await servicio.TienePermisoAsync(Entorno.Usuario(cuenta.Id, rol), modulo, accion);
        }

        [Theory(DisplayName = "CP-004 · Un Cliente no entra a funciones administrativas")]
        [Trait("Prioridad", "Crítica")]
        [InlineData(typeof(DashboardController), null)]
        [InlineData(typeof(UsuariosController), null)]
        [InlineData(typeof(RolesController), null)]
        [InlineData(typeof(AdminController), "Vuelos")]
        [InlineData(typeof(AdminController), "Reportes")]
        public async Task CP004_ClienteSinAdministracion(Type controlador, string? accion)
        {
            Assert.False(await Entorno.PuedeEntrarAsync("Cliente", controlador, accion));
        }

        [Fact(DisplayName = "CP-004 · Un Cliente no tiene permiso para ver ni crear vuelos")]
        [Trait("Prioridad", "Crítica")]
        public async Task CP004_ClienteSinPermisosDeVuelos()
        {
            Assert.False(await TienePermisoAsync("Cliente", "Cliente", "Vuelos", "Ver"));
            Assert.False(await TienePermisoAsync("Cliente", "Cliente", "Vuelos", "Crear"));
        }

        [Fact(DisplayName = "CP-004 · Control: el Administrador sí entra a la gestión de vuelos")]
        [Trait("Prioridad", "Crítica")]
        public async Task CP004_AdministradorSiEntra()
        {
            Assert.True(await Entorno.PuedeEntrarAsync("Administrador", typeof(AdminController), "Vuelos"));
        }

        [Fact(DisplayName = "CP-023 · El Counter atiende reservas, compras y check-in")]
        [Trait("Prioridad", "Alta")]
        public async Task CP023_CounterAtiende()
        {
            Assert.True(await Entorno.PuedeEntrarAsync("Counter", typeof(ReservacionController)));
            Assert.True(await Entorno.PuedeEntrarAsync("Counter", typeof(CompraController)));
            Assert.True(await Entorno.PuedeEntrarAsync("Counter", typeof(CheckInController)));
            Assert.True(await Entorno.PuedeEntrarAsync("Counter", typeof(AdminController), "Gestion"));
            Assert.True(await TienePermisoAsync("Counter", "Counter", "Reservas", "Ver"));
        }

        [Fact(DisplayName = "CP-023 · El Counter no hace tareas exclusivas del Administrador")]
        [Trait("Prioridad", "Alta")]
        public async Task CP023_CounterSinTareasDeAdministrador()
        {
            Assert.False(await Entorno.PuedeEntrarAsync("Counter", typeof(AdminController), "Vuelos"));
            Assert.False(await Entorno.PuedeEntrarAsync("Counter", typeof(DashboardController)));
            Assert.False(await TienePermisoAsync("Counter", "Counter", "Reservas", "Eliminar"));
        }

        [Fact(DisplayName = "CP-024 · El Administrador gestiona usuarios y aeronaves")]
        [Trait("Prioridad", "Alta")]
        public async Task CP024_AdministradorGestiona()
        {
            Assert.True(await Entorno.PuedeEntrarAsync("Administrador", typeof(UsuariosController)));
            Assert.True(await Entorno.PuedeEntrarAsync("Administrador", typeof(AdminController),
                "Aeronaves"));
            Assert.True(await TienePermisoAsync("Administrador", "Administrador",
                "Aeronaves", "Actualizar"));
        }

        [Fact(DisplayName = "CP-024 · Una matrícula con caracteres inválidos se rechaza")]
        [Trait("Prioridad", "Alta")]
        public void CP024_MatriculaInvalida()
        {
            var aeronave = Datos.NuevaAeronave("aeronave-1");
            aeronave.matricula = "AV 01!";

            var estado = Entorno.Validar(aeronave);

            Assert.Contains("La matrícula solo puede tener letras, números y guiones.",
                Entorno.Errores(estado, "matricula"));
        }
    }
}
