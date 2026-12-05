// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
#nullable disable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Extensions.Logging;

namespace MoldeMVC_Core.Areas.Identity.Pages.Account.Manage
{
    public class DownloadPersonalDataModel : PageModel
    {
        private readonly UserManager<IdentityUser> _userManager;
        private readonly ILogger<DownloadPersonalDataModel> _logger;

        public DownloadPersonalDataModel(
            UserManager<IdentityUser> userManager,
            ILogger<DownloadPersonalDataModel> logger)
        {
            _userManager = userManager;
            _logger = logger;
        }

        public IActionResult OnGet()
        {
            return NotFound();
        }

        public async Task<IActionResult> OnPostAsync()
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null)
            {
                return NotFound("No se pudo cargar la información del usuario.");
            }

            _logger.LogInformation("User with ID '{UserId}' asked for their personal data.", _userManager.GetUserId(User));

            // Only include personal data for download
            var texto = new StringBuilder();
            texto.AppendLine("Datos personales - Aerolínea VIP");
            texto.AppendLine("Id: " + user.Id);
            texto.AppendLine("Usuario: " + user.UserName);
            texto.AppendLine("Correo electrónico: " + user.Email);
            texto.AppendLine("Correo confirmado: " + (user.EmailConfirmed ? "Sí" : "No"));
            texto.AppendLine("Cédula: " + user.PhoneNumber);
            texto.AppendLine("Doble factor activado: " + (user.TwoFactorEnabled ? "Sí" : "No"));

            var logins = await _userManager.GetLoginsAsync(user);
            foreach (var l in logins)
            {
                texto.AppendLine("Inicio de sesión externo (" + l.LoginProvider + "): " + l.ProviderKey);
            }

            texto.AppendLine("Clave del autenticador: " + await _userManager.GetAuthenticatorKeyAsync(user));

            return File(Encoding.UTF8.GetBytes(texto.ToString()), "text/plain", "DatosPersonales.txt");
        }
    }
}
