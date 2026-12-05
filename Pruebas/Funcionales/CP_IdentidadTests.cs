using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;

namespace Pruebas.Funcionales
{
    // CP-001, CP-002 y CP-003 · Registro e inicio de sesión contra AerolineaVIP_Identity (SQL Server)
    [Collection("Base de datos")]
    public class CP_IdentidadTests
    {
        private static IdentityUser NuevoUsuario(string? correo)
        {
            var codigo = Guid.NewGuid().ToString("N").Substring(0, 8);

            return new IdentityUser
            {
                UserName = "xunit" + codigo,
                Email = correo ?? "xunit" + codigo + "@pruebas.ec",
                PhoneNumber = "09" + Random.Shared.Next(10000000, 99999999)
            };
        }

        [Fact(DisplayName = "CP-001 · Registro válido: la cuenta se crea con el rol Cliente")]
        [Trait("Prioridad", "Crítica")]
        public async Task CP001_RegistroValido()
        {
            await using var alcance = Entorno.Identidad.CreateAsyncScope();
            var usuarios = alcance.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();
            var nuevo = NuevoUsuario(null);

            var creado = await usuarios.CreateAsync(nuevo, "Prueba2026*");

            try
            {
                Assert.True(creado.Succeeded, string.Join(" ", creado.Errors.Select(e => e.Description)));
                Assert.True((await usuarios.AddToRoleAsync(nuevo, "Cliente")).Succeeded);
                Assert.True(await usuarios.IsInRoleAsync(nuevo, "Cliente"));
                Assert.False(await usuarios.IsInRoleAsync(nuevo, "Administrador"));
            }
            finally
            {
                // La cuenta de prueba se borra para dejar la base como estaba
                if (creado.Succeeded)
                {
                    await usuarios.DeleteAsync(nuevo);
                }
            }
        }

        [Fact(DisplayName = "CP-001 · Contraseña fuera de la política: la cuenta no se crea")]
        [Trait("Prioridad", "Crítica")]
        public async Task CP001_ContrasenaDebil()
        {
            await using var alcance = Entorno.Identidad.CreateAsyncScope();
            var usuarios = alcance.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();
            var nuevo = NuevoUsuario(null);

            var creado = await usuarios.CreateAsync(nuevo, "clave");

            if (creado.Succeeded)
            {
                await usuarios.DeleteAsync(nuevo);
            }

            Assert.False(creado.Succeeded);
        }

        [Fact(DisplayName = "CP-001 · Correo ya registrado: la cuenta no se crea")]
        [Trait("Prioridad", "Crítica")]
        public async Task CP001_CorreoRepetido()
        {
            await using var alcance = Entorno.Identidad.CreateAsyncScope();
            var usuarios = alcance.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();
            var nuevo = NuevoUsuario("cliente@hotmail.com");

            var creado = await usuarios.CreateAsync(nuevo, "Prueba2026*");

            if (creado.Succeeded)
            {
                await usuarios.DeleteAsync(nuevo);
            }

            Assert.False(creado.Succeeded);
        }

        [Fact(DisplayName = "CP-002 · Inicio de sesión válido con el usuario Cliente")]
        [Trait("Prioridad", "Crítica")]
        public async Task CP002_InicioDeSesionValido()
        {
            await using var alcance = Entorno.Identidad.CreateAsyncScope();
            var usuarios = alcance.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();
            var sesion = alcance.ServiceProvider.GetRequiredService<SignInManager<IdentityUser>>();

            var cliente = await usuarios.FindByNameAsync("Cliente");
            Assert.NotNull(cliente);

            var resultado = await sesion.CheckPasswordSignInAsync(cliente, Entorno.Clave, false);

            Assert.True(resultado.Succeeded);
        }

        [Fact(DisplayName = "CP-003 · Contraseña incorrecta: acceso denegado sin dar detalles")]
        [Trait("Prioridad", "Crítica")]
        public async Task CP003_ContrasenaIncorrecta()
        {
            await using var alcance = Entorno.Identidad.CreateAsyncScope();
            var usuarios = alcance.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();
            var sesion = alcance.ServiceProvider.GetRequiredService<SignInManager<IdentityUser>>();

            var cliente = await usuarios.FindByNameAsync("Cliente");
            Assert.NotNull(cliente);

            // lockoutOnFailure: false, igual que la página de Login (no bloquea la cuenta de prueba)
            var resultado = await sesion.CheckPasswordSignInAsync(cliente, "Incorrecta2026*", false);

            Assert.False(resultado.Succeeded);
            Assert.False(resultado.IsLockedOut);
            Assert.False(resultado.IsNotAllowed);
            Assert.Equal("Failed", resultado.ToString());
        }

        [Fact(DisplayName = "CP-003 · Usuario inexistente: no se encuentra la cuenta")]
        [Trait("Prioridad", "Crítica")]
        public async Task CP003_UsuarioInexistente()
        {
            await using var alcance = Entorno.Identidad.CreateAsyncScope();
            var usuarios = alcance.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();

            Assert.Null(await usuarios.FindByNameAsync("usuario.que.no.existe"));
        }
    }
}
