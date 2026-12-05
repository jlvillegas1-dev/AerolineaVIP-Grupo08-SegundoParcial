//******************** Controlador de Gestión de Roles ********************
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace MoldeMVC_Core.Controllers
{
    // Acceso restringido exclusivamente al Superusuario
    [Authorize(Roles = "Superusuario")]
    public class RolesController : Controller
    {
        private readonly RoleManager<IdentityRole> _roleManager;
        private readonly ILogger<RolesController> _logger;
        private static readonly HashSet<string> _rolesProtegidos = new(StringComparer.OrdinalIgnoreCase)
        {
            "Superusuario",
            "Administrador",
            "Counter",
            "Cliente",
            "Pasajero"
        };

        // Inyección de dependencias de RoleManager y ILogger para manipular AspNetRoles
        public RolesController(RoleManager<IdentityRole> roleManager, ILogger<RolesController> logger)
        {
            _roleManager = roleManager;
            _logger = logger;
        }

        // Muestra la lista de roles registrados en la base de datos
        public async Task<IActionResult> Index()
        {
            try
            {
                var roles = await _roleManager.Roles.ToListAsync();
                return View(roles);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al obtener la lista de roles.");
                TempData["Error"] = "No se pudo cargar la lista de roles. Intente nuevamente.";
                return View(new List<IdentityRole>());
            }
        }

        // Muestra el formulario para registrar un nuevo rol
        public async Task<IActionResult> Create()
        {
            ViewBag.PermisosActivos = new List<string>();
            ViewBag.RolesExistentes = await _roleManager.Roles.Select(r => r.Name!).ToListAsync();
            return View();
        }

        // Inserta un nuevo rol en la tabla AspNetRoles con sus permisos
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(string roleName, string[] permisosSeleccionados)
        {
            ViewBag.PermisosActivos = permisosSeleccionados == null ? new List<string>() : permisosSeleccionados.ToList();

            if (string.IsNullOrWhiteSpace(roleName))
            {
                ModelState.AddModelError("", "El nombre del rol es obligatorio.");
                return View();
            }

            try
            {
                var nombreLimpio = roleName.Trim();
                if (await _roleManager.RoleExistsAsync(nombreLimpio))
                {
                    ModelState.AddModelError("", $"El rol '{nombreLimpio}' ya existe.");
                    return View();
                }

                var rol = new IdentityRole(nombreLimpio);
                var resultado = await _roleManager.CreateAsync(rol);
                if (resultado.Succeeded)
                {
                    await GuardarPermisosAsync(rol, permisosSeleccionados);
                    return RedirectToAction(nameof(Index));
                }

                foreach (var error in resultado.Errors)
                {
                    ModelState.AddModelError("", error.Description);
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al crear el rol {RoleName}.", roleName);
                ModelState.AddModelError("", "Ocurrió un error inesperado al crear el rol.");
            }

            return View();
        }

        // Muestra el formulario para editar el nombre y los permisos de un rol existente
        public async Task<IActionResult> Edit(string id)
        {
            if (string.IsNullOrEmpty(id)) return NotFound();

            try
            {
                var role = await _roleManager.FindByIdAsync(id);
                if (role == null) return NotFound();

                if (role.Name == "Superusuario")
                {
                    TempData["Error"] = "El rol 'Superusuario' tiene acceso total y no se puede editar.";
                    return RedirectToAction(nameof(Index));
                }

                var claimsExistentes = await _roleManager.GetClaimsAsync(role);
                ViewBag.PermisosActivos = claimsExistentes
                    .Where(c => c.Type == "Permission")
                    .Select(c => c.Value)
                    .ToList();
                ViewBag.Protegido = _rolesProtegidos.Contains(role.Name ?? "");

                return View(role);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al buscar el rol {RoleId} para edición.", id);
                TempData["Error"] = "No se pudo cargar el rol seleccionado.";
                return RedirectToAction(nameof(Index));
            }
        }

        // Actualiza el nombre y los permisos del rol en la base de datos
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(string id, string roleName, string[] permisosSeleccionados)
        {
            if (string.IsNullOrEmpty(id)) return NotFound();

            IdentityRole? role = null;
            try
            {
                role = await _roleManager.FindByIdAsync(id);
                if (role == null) return NotFound();

                if (role.Name == "Superusuario")
                {
                    TempData["Error"] = "El rol 'Superusuario' tiene acceso total y no se puede modificar.";
                    return RedirectToAction(nameof(Index));
                }

                ViewBag.PermisosActivos = permisosSeleccionados == null ? new List<string>() : permisosSeleccionados.ToList();
                ViewBag.Protegido = _rolesProtegidos.Contains(role.Name ?? "");

                if (!_rolesProtegidos.Contains(role.Name ?? ""))
                {
                    if (string.IsNullOrWhiteSpace(roleName))
                    {
                        ModelState.AddModelError("", "El nombre del rol no puede quedar vacío.");
                        return View(role);
                    }

                    role.Name = roleName.Trim();
                    var resultado = await _roleManager.UpdateAsync(role);
                    if (!resultado.Succeeded)
                    {
                        foreach (var error in resultado.Errors)
                        {
                            ModelState.AddModelError("", error.Description);
                        }
                        return View(role);
                    }
                }

                await GuardarPermisosAsync(role, permisosSeleccionados);
                return RedirectToAction(nameof(Index));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al actualizar el rol {RoleId}.", id);
                ModelState.AddModelError("", "Ocurrió un error inesperado al actualizar el rol.");
            }

            return View(role ?? new IdentityRole { Id = id, Name = roleName });
        }

        // Elimina el rol seleccionado de AspNetRoles
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(string id)
        {
            if (string.IsNullOrEmpty(id))
            {
                TempData["Error"] = "Identificador de rol inválido.";
                return RedirectToAction(nameof(Index));
            }

            try
            {
                var role = await _roleManager.FindByIdAsync(id);
                if (role == null)
                {
                    TempData["Error"] = "El rol que intenta eliminar no existe.";
                    return RedirectToAction(nameof(Index));
                }

                if (!string.IsNullOrEmpty(role.Name) && _rolesProtegidos.Contains(role.Name))
                {
                    TempData["Error"] = $"El rol '{role.Name}' es un rol del sistema y no se puede eliminar.";
                    return RedirectToAction(nameof(Index));
                }

                var resultado = await _roleManager.DeleteAsync(role);
                if (!resultado.Succeeded)
                {
                    TempData["Error"] = "No se pudo eliminar el rol: " + string.Join(", ", resultado.Errors.Select(e => e.Description));
                }
            }
            catch (DbUpdateException ex)
            {
                _logger.LogError(ex, "Error de integridad al eliminar el rol {RoleId}.", id);
                TempData["Error"] = "No se puede eliminar el rol porque tiene usuarios o permisos asociados.";
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error inesperado al eliminar el rol {RoleId}.", id);
                TempData["Error"] = "Ocurrió un error inesperado al eliminar el rol.";
            }

            return RedirectToAction(nameof(Index));
        }

        // Guarda los switches seleccionados directamente como claims en AspNetRoleClaims
        private async Task GuardarPermisosAsync(IdentityRole rol, string[] permisosSeleccionados)
        {
            // Elimina los claims previos para evitar duplicados
            var claimsActuales = await _roleManager.GetClaimsAsync(rol);
            foreach (var claim in claimsActuales.Where(c => c.Type == "Permission"))
            {
                var removeResult = await _roleManager.RemoveClaimAsync(rol, claim);
                if (!removeResult.Succeeded)
                {
                    _logger.LogWarning("Error al remover el claim {Claim} del rol {RolId}.", claim.Value, rol.Id);
                }
            }

            // Inserta únicamente los permisos cuyos switches quedaron activados
            if (permisosSeleccionados != null)
            {
                foreach (var permiso in permisosSeleccionados)
                {
                    var addResult = await _roleManager.AddClaimAsync(rol, new Claim("Permission", permiso));
                    if (!addResult.Succeeded)
                    {
                        _logger.LogWarning("Error al agregar el claim {Claim} al rol {RolId}.", permiso, rol.Id);
                    }
                }
            }
        }
    }
}
//*************************************************************************
