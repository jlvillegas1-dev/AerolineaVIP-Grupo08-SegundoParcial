using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using System;
using System.Threading.Tasks;

namespace MoldeMVC_Core.Roles
{
    public class RolesUsuarios
    {
        public static async Task InitializeRoles(IServiceProvider serviceProvider)
        {
            //******************** Definición de roles reales del sistema ********************
            var logger = serviceProvider.GetService<ILogger<RolesUsuarios>>();

            try
            {
                var roleManager = serviceProvider.GetRequiredService<RoleManager<IdentityRole>>();
                var userManager = serviceProvider.GetRequiredService<UserManager<IdentityUser>>();

                string[] roles = { "Superusuario", "Administrador", "Counter", "Cliente", "Pasajero" };
                foreach (var role in roles)
                {
                    if (!await roleManager.RoleExistsAsync(role))
                    {
                        var roleResult = await roleManager.CreateAsync(new IdentityRole(role));
                        if (!roleResult.Succeeded)
                        {
                            logger?.LogWarning("No se pudo crear el rol {Role}: {Errors}", role, string.Join(", ", roleResult.Errors.Select(e => e.Description)));
                        }
                    }
                }

                // Definición de usuarios semilla con sus roles asignados
                var users = new[]
                {
                    new { Username = "Superusuario", Email = "superusuario@hotmail.com", Password = "Aerolinea2026*", Roles = new[] { "Superusuario" } },
                    new { Username = "Administrador", Email = "admin@hotmail.com", Password = "Aerolinea2026*", Roles = new[] { "Administrador" } },
                    new { Username = "Counter", Email = "counter@hotmail.com", Password = "Aerolinea2026*", Roles = new[] { "Counter" } },
                    new { Username = "Cliente", Email = "cliente@hotmail.com", Password = "Aerolinea2026*", Roles = new[] { "Cliente" } },
                    new { Username = "Pasajero", Email = "pasajero@hotmail.com", Password = "Aerolinea2026*", Roles = new[] { "Pasajero" } }
                };
                //********************************************************************************

                foreach (var userInfo in users)
                {
                    var user = await userManager.FindByNameAsync(userInfo.Username);

                    if (user == null)
                    {
                        user = new IdentityUser
                        {
                            UserName = userInfo.Username,
                            Email = userInfo.Email,
                            EmailConfirmed = true
                        };

                        var result = await userManager.CreateAsync(user, userInfo.Password);
                        if (result.Succeeded)
                        {
                            foreach (var role in userInfo.Roles)
                            {
                                var addRoleResult = await userManager.AddToRoleAsync(user, role);
                                if (!addRoleResult.Succeeded)
                                {
                                    logger?.LogWarning("No se pudo asignar el rol {Role} al usuario {User}.", role, userInfo.Username);
                                }
                            }
                        }
                        else
                        {
                            logger?.LogWarning("No se pudo crear el usuario {User}: {Errors}", userInfo.Username, string.Join(", ", result.Errors.Select(e => e.Description)));
                        }
                    }
                    else
                    {
                        foreach (var role in userInfo.Roles)
                        {
                            if (!await userManager.IsInRoleAsync(user, role))
                            {
                                var addRoleResult = await userManager.AddToRoleAsync(user, role);
                                if (!addRoleResult.Succeeded)
                                {
                                    logger?.LogWarning("No se pudo asignar el rol {Role} al usuario existente {User}.", role, userInfo.Username);
                                }
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                logger?.LogError(ex, "Error inesperado durante la inicialización de roles y usuarios semilla.");
            }
        }
    }
}
