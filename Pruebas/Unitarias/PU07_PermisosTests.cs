using MoldeMVC_Core.Controllers;

namespace Pruebas.Unitarias
{
    // PU-07 · Permisos: una acción fuera del rol asignado es denegada ([Authorize(Roles = ...)])
    public class PU07_PermisosTests
    {
        [Fact(DisplayName = "PU-07 · Un Cliente no puede administrar roles")]
        public async Task Cliente_NoAdministraRoles()
        {
            Assert.False(await Entorno.PuedeEntrarAsync("Cliente", typeof(RolesController)));
        }

        [Fact(DisplayName = "PU-07 · Un Administrador no puede administrar roles (solo Superusuario)")]
        public async Task Administrador_NoAdministraRoles()
        {
            Assert.False(await Entorno.PuedeEntrarAsync("Administrador", typeof(RolesController)));
        }

        [Fact(DisplayName = "PU-07 · Un Pasajero no puede reservar ni comprar")]
        public async Task Pasajero_NoReservaNiCompra()
        {
            Assert.False(await Entorno.PuedeEntrarAsync("Pasajero", typeof(ReservacionController)));
            Assert.False(await Entorno.PuedeEntrarAsync("Pasajero", typeof(CompraController)));
        }

        [Fact(DisplayName = "PU-07 · Control: el Superusuario sí administra roles")]
        public async Task Superusuario_AdministraRoles()
        {
            Assert.True(await Entorno.PuedeEntrarAsync("Superusuario", typeof(RolesController)));
        }
    }
}
