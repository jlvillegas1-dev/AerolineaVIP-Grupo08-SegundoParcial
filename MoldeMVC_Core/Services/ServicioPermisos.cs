//******************** Servicio de Verificación de Permisos ********************
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;
using System.Security.Claims;

namespace MoldeMVC_Core.Services
{
    public class ServicioPermisos
    {
        private readonly UserManager<IdentityUser> _userManager;
        private readonly RoleManager<IdentityRole> _roleManager;
        private readonly ILogger<ServicioPermisos> _logger;

        // Inyección de dependencias de UserManager, RoleManager y ILogger
        public ServicioPermisos(UserManager<IdentityUser> userManager, RoleManager<IdentityRole> roleManager, ILogger<ServicioPermisos> logger)
        {
            _userManager = userManager;
            _roleManager = roleManager;
            _logger = logger;
        }

        // Valida en tiempo real si el usuario autenticado tiene el permiso requerido en su rol o en su usuario
        public async Task<bool> TienePermisoAsync(ClaimsPrincipal user, string modulo, string accion)
        {
            if (user == null || user.Identity?.IsAuthenticated != true) return false;
            if (string.IsNullOrWhiteSpace(modulo) || string.IsNullOrWhiteSpace(accion)) return false;

            // Superusuario cuenta con acceso irrestricto
            if (user.IsInRole("Superusuario") || user.Identity?.Name == "Superusuario") return true;

            try
            {
                var usuario = await _userManager.GetUserAsync(user);
                if (usuario == null) return false;

                var claimsUsuario = await _userManager.GetClaimsAsync(usuario);
                if (claimsUsuario.Any(c => c.Type == "Permission" && c.Value == $"{modulo}.{accion}"))
                {
                    return true;
                }

                var roles = await _userManager.GetRolesAsync(usuario);
                foreach (var rolNombre in roles)
                {
                    var rol = await _roleManager.FindByNameAsync(rolNombre);
                    if (rol != null)
                    {
                        var claims = await _roleManager.GetClaimsAsync(rol);
                        if (claims.Any(c => c.Type == "Permission" && c.Value == $"{modulo}.{accion}"))
                        {
                            return true;
                        }
                    }
                }
                return false;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al verificar el permiso {Modulo}.{Accion} para el usuario {User}.", modulo, accion, user.Identity?.Name);
                // Por seguridad, ante un fallo de consulta se deniega el acceso
                return false;
            }
        }
    }
}
//******************************************************************************
