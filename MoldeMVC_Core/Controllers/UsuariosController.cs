//******************** Controlador de Gestión de Usuarios y Roles ********************
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace MoldeMVC_Core.Controllers
{
    // Acceso para el Superusuario y el Administrador
    [Authorize(Roles = "Superusuario,Administrador")]
    public class UsuariosController : Controller
    {
        private readonly UserManager<IdentityUser> _userManager;
        private readonly RoleManager<IdentityRole> _roleManager;
        private readonly ILogger<UsuariosController> _logger;

        // Inyección de dependencias de UserManager, RoleManager y ILogger
        public UsuariosController(UserManager<IdentityUser> userManager, RoleManager<IdentityRole> roleManager, ILogger<UsuariosController> logger)
        {
            _userManager = userManager;
            _roleManager = roleManager;
            _logger = logger;
        }

        // Muestra la lista de usuarios registrados y pasa sus roles mediante ViewBag
        public async Task<IActionResult> Index()
        {
            try
            {
                var usuarios = await _userManager.Users.ToListAsync();
                var rolesPorUsuario = new Dictionary<string, IList<string>>();

                var editables = new List<string>();

                foreach (var user in usuarios)
                {
                    rolesPorUsuario[user.Id] = await _userManager.GetRolesAsync(user);

                    if (PuedeEditar(user, rolesPorUsuario[user.Id]))
                    {
                        editables.Add(user.Id);
                    }
                }

                ViewBag.RolesPorUsuario = rolesPorUsuario;
                ViewBag.Editables = editables;
                return View(usuarios);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al cargar la lista de usuarios y roles.");
                TempData["Error"] = "No se pudo cargar la lista de usuarios. Intente nuevamente.";
                ViewBag.RolesPorUsuario = new Dictionary<string, IList<string>>();
                ViewBag.Editables = new List<string>();
                return View(new List<IdentityUser>());
            }
        }

        // Carga la pantalla de edición de roles pasando el IdentityUser, los roles y los permisos en ViewBag
        public async Task<IActionResult> EditarRoles(string usuarioId, string? origen)
        {
            if (string.IsNullOrEmpty(usuarioId)) return NotFound();

            try
            {
                var user = await _userManager.FindByIdAsync(usuarioId);
                if (user == null) return NotFound();

                var rolesUsuario = await _userManager.GetRolesAsync(user);
                if (!PuedeEditar(user, rolesUsuario))
                {
                    TempData["Error"] = "No tienes permiso para editar los roles de este usuario.";
                    return RedirectToAction(nameof(Index));
                }

                ViewBag.RolesDisponibles = await RolesQuePuedeDarAsync();
                ViewBag.RolesAsignados = rolesUsuario;
                ViewBag.Origen = origen;

                var claimsUsuario = await _userManager.GetClaimsAsync(user);
                ViewBag.PermisosActivos = claimsUsuario
                    .Where(c => c.Type == "Permission")
                    .Select(c => c.Value)
                    .ToList();

                return View(user);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al cargar los roles del usuario {UsuarioId}.", usuarioId);
                TempData["Error"] = "No se pudieron cargar los roles del usuario seleccionado.";
                return RedirectToAction(nameof(Index));
            }
        }

        // Actualiza los roles y los permisos del usuario recibiendo los checkboxes seleccionados
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> EditarRoles(string usuarioId, string[] rolesSeleccionados, string[] permisosSeleccionados, string? origen)
        {
            if (string.IsNullOrEmpty(usuarioId)) return NotFound();

            try
            {
                var user = await _userManager.FindByIdAsync(usuarioId);
                if (user == null) return NotFound();

                var rolesActuales = await _userManager.GetRolesAsync(user);
                if (!PuedeEditar(user, rolesActuales))
                {
                    TempData["Error"] = "No tienes permiso para editar los roles de este usuario.";
                    return RedirectToAction(nameof(Index));
                }

                var rolesPermitidos = await RolesQuePuedeDarAsync();
                if (rolesSeleccionados != null && rolesSeleccionados.Any(r => !rolesPermitidos.Contains(r)))
                {
                    TempData["Error"] = "Uno de los roles seleccionados no se puede asignar.";
                    return RedirectToAction(nameof(Index));
                }

                var removeResult = await _userManager.RemoveFromRolesAsync(user, rolesActuales);
                if (!removeResult.Succeeded)
                {
                    TempData["Error"] = "No se pudieron remover los roles actuales del usuario.";
                    return RedirectToAction(nameof(Index));
                }

                if (rolesSeleccionados != null && rolesSeleccionados.Any())
                {
                    var addResult = await _userManager.AddToRolesAsync(user, rolesSeleccionados);
                    if (!addResult.Succeeded)
                    {
                        TempData["Error"] = "No se pudieron asignar algunos roles al usuario.";
                        return RedirectToAction(nameof(Index));
                    }
                }

                var claimsActuales = await _userManager.GetClaimsAsync(user);
                var permisosActuales = claimsActuales.Where(c => c.Type == "Permission").ToList();
                if (permisosActuales.Any())
                {
                    var removeClaimsResult = await _userManager.RemoveClaimsAsync(user, permisosActuales);
                    if (!removeClaimsResult.Succeeded)
                    {
                        TempData["Error"] = "No se pudieron remover los permisos actuales del usuario.";
                        return RedirectToAction(nameof(Index));
                    }
                }

                if (permisosSeleccionados != null && permisosSeleccionados.Any())
                {
                    var nuevosPermisos = permisosSeleccionados.Select(p => new Claim("Permission", p));
                    var addClaimsResult = await _userManager.AddClaimsAsync(user, nuevosPermisos);
                    if (!addClaimsResult.Succeeded)
                    {
                        TempData["Error"] = "No se pudieron asignar algunos permisos al usuario.";
                        return RedirectToAction(nameof(Index));
                    }
                }

                // Actualiza la estampa de seguridad del usuario para refrescar su estado
                await _userManager.UpdateSecurityStampAsync(user);

                if (origen == "Gestion")
                {
                    return RedirectToAction("Gestion", "Admin");
                }

                return RedirectToAction(nameof(Index));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al actualizar los roles del usuario {UsuarioId}.", usuarioId);
                TempData["Error"] = "Ocurrió un error inesperado al actualizar los roles y permisos del usuario.";
                return RedirectToAction(nameof(Index));
            }
        }

        private async Task<List<string>> RolesQuePuedeDarAsync()
        {
            var roles = await _roleManager.Roles.Select(r => r.Name!).ToListAsync();

            if (User.IsInRole("Superusuario"))
            {
                return roles;
            }

            return roles.Where(r => r != "Superusuario" && r != "Administrador").ToList();
        }

        private bool PuedeEditar(IdentityUser user, IList<string> rolesDelUsuario)
        {
            if (user.Id == _userManager.GetUserId(User))
            {
                return false;
            }

            if (User.IsInRole("Superusuario"))
            {
                return true;
            }

            return !rolesDelUsuario.Contains("Superusuario") && !rolesDelUsuario.Contains("Administrador");
        }
    }
}
//*************************************************************************************
