//******************** Controlador de Gestión de Usuarios y Roles ********************
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MongoDB.Driver;
using MoldeMVC_Core.Data;
using MoldeMVC_Core.Models;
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
        private readonly AerolineaMongoContext _context;

        // Inyección de dependencias de UserManager, RoleManager y ILogger
        public UsuariosController(UserManager<IdentityUser> userManager, RoleManager<IdentityRole> roleManager, ILogger<UsuariosController> logger, AerolineaMongoContext context)
        {
            _userManager = userManager;
            _roleManager = roleManager;
            _logger = logger;
            _context = context;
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

        public async Task<IActionResult> Details(string id)
        {
            if (string.IsNullOrEmpty(id)) return NotFound();

            try
            {
                var user = await _userManager.FindByIdAsync(id);
                if (user == null) return NotFound();

                var roles = await _userManager.GetRolesAsync(user);

                ViewBag.Roles = roles;
                ViewBag.Editable = PuedeEditar(user, roles);
                var reservasUsuario = await _context.Reservas
                    .Find(r => r.usuarioId == id)
                    .ToListAsync();

                ViewBag.Reservas = reservasUsuario.Count;
                return View(user);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al cargar el usuario {UsuarioId}.", id);
                TempData["Error"] = "No se pudo cargar el usuario seleccionado.";
                return RedirectToAction(nameof(Index));
            }
        }

        public async Task<IActionResult> Create()
        {
            ViewBag.RolesDisponibles = await RolesQuePuedeDarAsync();
            return View(new IdentityUser());
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create([Bind("UserName,Email,PhoneNumber")] IdentityUser usuario, string? password, string? rol)
        {
            var rolesPermitidos = await RolesQuePuedeDarAsync();

            ValidarDatosUsuario(usuario, "");

            if (string.IsNullOrEmpty(password))
            {
                ModelState.AddModelError("password", "La contraseña es obligatoria.");
            }

            if (string.IsNullOrEmpty(rol) || !rolesPermitidos.Contains(rol))
            {
                ModelState.AddModelError("rol", "Seleccione un rol permitido.");
            }

            var cedula = (usuario.PhoneNumber ?? "").Trim();

            if (cedula != "" && await _userManager.Users.AnyAsync(u => u.PhoneNumber == cedula))
            {
                ModelState.AddModelError("PhoneNumber", "Ya existe una cuenta registrada con esta cédula.");
            }

            if (!ModelState.IsValid)
            {
                ViewBag.RolesDisponibles = rolesPermitidos;
                ViewBag.Rol = rol;
                return View(usuario);
            }

            try
            {
                var nuevo = new IdentityUser
                {
                    UserName = (usuario.UserName ?? "").Trim(),
                    Email = (usuario.Email ?? "").Trim(),
                    PhoneNumber = cedula,
                    EmailConfirmed = true
                };

                var resultado = await _userManager.CreateAsync(nuevo, password!);

                if (!resultado.Succeeded)
                {
                    foreach (var error in resultado.Errors)
                    {
                        ModelState.AddModelError("", error.Description);
                    }

                    ViewBag.RolesDisponibles = rolesPermitidos;
                    ViewBag.Rol = rol;
                    return View(usuario);
                }

                await _userManager.AddToRoleAsync(nuevo, rol!);

                TempData["Mensaje"] = "Usuario " + nuevo.UserName + " creado con el rol " + rol + ".";
                return RedirectToAction(nameof(Index));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al crear el usuario.");
                ModelState.AddModelError("", "Ocurrió un error inesperado al crear el usuario.");
                ViewBag.RolesDisponibles = rolesPermitidos;
                ViewBag.Rol = rol;
                return View(usuario);
            }
        }

        public async Task<IActionResult> Edit(string id)
        {
            if (string.IsNullOrEmpty(id)) return NotFound();

            var user = await _userManager.FindByIdAsync(id);
            if (user == null) return NotFound();

            var roles = await _userManager.GetRolesAsync(user);
            if (!PuedeEditar(user, roles))
            {
                TempData["Error"] = "No tienes permiso para editar este usuario.";
                return RedirectToAction(nameof(Index));
            }

            return View(user);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(string id, [Bind("Id,UserName,Email,PhoneNumber")] IdentityUser usuario)
        {
            if (string.IsNullOrEmpty(id) || id != usuario.Id) return NotFound();

            var user = await _userManager.FindByIdAsync(id);
            if (user == null) return NotFound();

            var roles = await _userManager.GetRolesAsync(user);
            if (!PuedeEditar(user, roles))
            {
                TempData["Error"] = "No tienes permiso para editar este usuario.";
                return RedirectToAction(nameof(Index));
            }

            ValidarDatosUsuario(usuario, user.PhoneNumber ?? "");

            var cedula = (usuario.PhoneNumber ?? "").Trim();

            if (cedula != "" && await _userManager.Users.AnyAsync(u => u.PhoneNumber == cedula && u.Id != id))
            {
                ModelState.AddModelError("PhoneNumber", "Ya existe otra cuenta registrada con esta cédula.");
            }

            if (!ModelState.IsValid)
            {
                return View(usuario);
            }

            try
            {
                var errores = new List<string>();

                var resultadoUsuario = await _userManager.SetUserNameAsync(user, (usuario.UserName ?? "").Trim());
                errores.AddRange(resultadoUsuario.Errors.Select(e => e.Description));

                if (resultadoUsuario.Succeeded)
                {
                    var resultadoCorreo = await _userManager.SetEmailAsync(user, (usuario.Email ?? "").Trim());
                    errores.AddRange(resultadoCorreo.Errors.Select(e => e.Description));

                    var resultadoCedula = await _userManager.SetPhoneNumberAsync(user, cedula);
                    errores.AddRange(resultadoCedula.Errors.Select(e => e.Description));
                }

                if (errores.Any())
                {
                    foreach (var error in errores)
                    {
                        ModelState.AddModelError("", error);
                    }

                    return View(usuario);
                }

                // Actualiza la estampa de seguridad del usuario para refrescar su estado
                await _userManager.UpdateSecurityStampAsync(user);

                TempData["Mensaje"] = "Datos del usuario " + user.UserName + " actualizados.";
                return RedirectToAction(nameof(Index));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al actualizar el usuario {UsuarioId}.", id);
                ModelState.AddModelError("", "Ocurrió un error inesperado al actualizar el usuario.");
                return View(usuario);
            }
        }

        public async Task<IActionResult> Delete(string id)
        {
            if (string.IsNullOrEmpty(id)) return NotFound();

            var user = await _userManager.FindByIdAsync(id);
            if (user == null) return NotFound();

            var roles = await _userManager.GetRolesAsync(user);
            if (!PuedeEditar(user, roles))
            {
                TempData["Error"] = "No tienes permiso para eliminar este usuario.";
                return RedirectToAction(nameof(Index));
            }

            ViewBag.Roles = roles;
            var reservasUsuario = await _context.Reservas
                .Find(r => r.usuarioId == id)
                .ToListAsync();

            ViewBag.Reservas = reservasUsuario.Count;
            return View(user);
        }

        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(string id)
        {
            if (string.IsNullOrEmpty(id)) return NotFound();

            try
            {
                var user = await _userManager.FindByIdAsync(id);
                if (user == null) return NotFound();

                var roles = await _userManager.GetRolesAsync(user);
                if (!PuedeEditar(user, roles))
                {
                    TempData["Error"] = "No tienes permiso para eliminar este usuario.";
                    return RedirectToAction(nameof(Index));
                }

                var tieneReservas = await _context.Reservas
                    .Find(r => r.usuarioId == id)
                    .AnyAsync();

                if (tieneReservas)
                {
                    TempData["Error"] = "No se puede eliminar el usuario " + user.UserName + " porque tiene reservas registradas.";
                    return RedirectToAction(nameof(Index));
                }

                var resultado = await _userManager.DeleteAsync(user);

                if (!resultado.Succeeded)
                {
                    TempData["Error"] = "No se pudo eliminar el usuario: " + string.Join(", ", resultado.Errors.Select(e => e.Description));
                    return RedirectToAction(nameof(Index));
                }

                TempData["Mensaje"] = "Usuario " + user.UserName + " eliminado.";
                return RedirectToAction(nameof(Index));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al eliminar el usuario {UsuarioId}.", id);
                TempData["Error"] = "Ocurrió un error inesperado al eliminar el usuario.";
                return RedirectToAction(nameof(Index));
            }
        }

        private void ValidarDatosUsuario(IdentityUser usuario, string cedulaAnterior)
        {
            if (string.IsNullOrWhiteSpace(usuario.UserName))
            {
                ModelState.AddModelError("UserName", "El usuario es obligatorio.");
            }

            if (string.IsNullOrWhiteSpace(usuario.Email))
            {
                ModelState.AddModelError("Email", "El correo electrónico es obligatorio.");
            }

            var cedula = (usuario.PhoneNumber ?? "").Trim();
            var pasajero = new Pasajero();

            if (cedula.Length != 10 || cedula.Any(c => c < '0' || c > '9'))
            {
                ModelState.AddModelError("PhoneNumber", "La cédula debe tener 10 dígitos.");
            }
            else if (cedula != cedulaAnterior && !pasajero.CedulaValida(cedula))
            {
                ModelState.AddModelError("PhoneNumber", "Cédula inválida " + cedula);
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
