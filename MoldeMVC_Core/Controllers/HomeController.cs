using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using MongoDB.Driver;
using MoldeMVC_Core.Data;
using MoldeMVC_Core.Models;
using System.Diagnostics;

namespace MoldeMVC_Core.Controllers
{
    public class HomeController : Controller
    {
        private readonly ILogger<HomeController> _logger;
        private readonly UserManager<IdentityUser> _userManager;
        private readonly AerolineaMongoContext _context;

        public HomeController(ILogger<HomeController> logger, UserManager<IdentityUser> userManager, AerolineaMongoContext context)
        {
            _logger = logger;
            _userManager = userManager;
            _context = context;
        }

        public async Task<IActionResult> Index()
        {
            if (User.IsInRole("Superusuario") || User.IsInRole("Administrador"))
            {
                return RedirectToAction("Index", "Dashboard");
            }

            var rutas = await _context.Rutas.Find(r => r.activa).ToListAsync();
            var aeropuertos = await _context.Aeropuertos.Find(a => a.activo).ToListAsync();

            ViewBag.Aeropuertos = aeropuertos;
            ViewBag.Nombres = aeropuertos.ToDictionary(a => a.codigoIATA, a => a.localidad);
            ViewBag.Rutas = rutas.OrderBy(r => r.idSql).ToList();
            return View();
        }

        public async Task<IActionResult> Privacy()
        {
            ViewBag.Emisor = await _context.DatosEmisor
                .Find(Builders<DatosEmisor>.Filter.Empty)
                .FirstOrDefaultAsync();
            return View();
        }

        //******************** Acciones públicas para NavBar sin autenticación ********************
        // Retorna la vista informativa del sistema
        public async Task<IActionResult> About()
        {
            var aeronaves = await _context.Aeronaves
                .Find(Builders<Aeronave>.Filter.Empty)
                .ToListAsync();

            var rutas = await _context.Rutas
                .Find(r => r.activa)
                .ToListAsync();

            ViewBag.TotalAeronaves = aeronaves.Count;
            ViewBag.TotalRutas = rutas.Count;
            return View();
        }

        // Retorna la vista de información de contacto
        public async Task<IActionResult> Contact()
        {
            ViewBag.Emisor = await _context.DatosEmisor
                .Find(Builders<DatosEmisor>.Filter.Empty)
                .FirstOrDefaultAsync();
            return View();
        }
        //****************************************************************************************

        //******************** Conocer rol del usuario actual ********************
        public async Task<IActionResult> VerRoles()
        {
            if (User.Identity?.IsAuthenticated != true)
            {
                return RedirectToAction("Index");
            }

            try
            {
                var user = await _userManager.GetUserAsync(User);
                if (user == null)
                {
                    ViewBag.Roles = new List<string>();
                    return View();
                }

                var roles = await _userManager.GetRolesAsync(user);
                ViewBag.Roles = roles;
                ViewBag.NombreUsuario = user.UserName;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al consultar los roles del usuario actual.");
                TempData["Error"] = "No se pudo consultar la información de tu rol en este momento.";
                ViewBag.Roles = new List<string>();
            }

            return View();
        }
        //************************************************************************

        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public async Task<IActionResult> Error()
        {
            return await Task.FromResult(View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier }));
        }
    }
}