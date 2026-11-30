using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.Google;
using Microsoft.AspNetCore.Authentication.MicrosoftAccount;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using MongoDB.Driver;
using MoldeMVC_Core.Data;
using MoldeMVC_Core.Models;
using MoldeMVC_Core.Roles;
using MoldeMVC_Core.Services;

var builder = WebApplication.CreateBuilder(args);
// Add services to the container.
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection") ?? throw new InvalidOperationException("Connection string 'DefaultConnection' not found.");
builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlServer(connectionString));
builder.Services.AddDatabaseDeveloperPageExceptionFilter();

// =====================
// 2. MongoDB
// Lee la sección "MongoDb" de appsettings.json
// =====================
builder.Services.Configure<MongoDbSettings>(
    builder.Configuration.GetSection("MongoDb"));

builder.Services.AddSingleton<IMongoClient>(sp =>
{
    var settings = sp.GetRequiredService<IOptions<MongoDbSettings>>().Value;
    return new MongoClient(settings.ConnectionString);
});

builder.Services.AddSingleton(sp =>
{
    var settings = sp.GetRequiredService<IOptions<MongoDbSettings>>().Value;
    var client = sp.GetRequiredService<IMongoClient>();
    return client.GetDatabase(settings.DatabaseName);
});

builder.Services.AddSingleton<AerolineaMongoContext>();

builder.Services.AddControllersWithViews();

/*
    Se agrega el servicio de autenticación al proyecto.
    Esto permite que la aplicación pueda iniciar sesión usando
    proveedores externos, en este caso Microsoft y Google.
*/
builder.Services.AddAuthentication()

    /*
        Se configura Microsoft como proveedor externo de autenticación.
        Esto permitirá que el usuario pueda iniciar sesión con una cuenta Microsoft.
    */
    .AddMicrosoftAccount(opciones =>
    {
        /*
            Se obtiene el ID de cliente desde el archivo appsettings.json.
            Este valor corresponde al "Id. de aplicación cliente"
            copiado desde Microsoft Entra ID.
        */
        opciones.ClientId = builder.Configuration["MicrosoftClientId"]!;

        /*
            Se obtiene el secreto del cliente desde el archivo appsettings.json.
            Este valor corresponde al "Valor" del secreto creado en Azure.
            No se debe colocar el Id. de secreto.
        */
        opciones.ClientSecret = builder.Configuration["MicrosoftSecretId"]!;
    })

    /*
        Se configura Google como proveedor externo de autenticación.
        Esto permitirá que el usuario pueda iniciar sesión con una cuenta Google.
    */
    .AddGoogle(opciones =>
    {
        /*
            Se obtiene el ID de cliente desde el archivo appsettings.json.
            Este valor corresponde al "ID de cliente"
            copiado desde Google Cloud Console.
        */
        opciones.ClientId = builder.Configuration["GoogleClientId"]!;

        /*
            Se obtiene el secreto del cliente desde el archivo appsettings.json.
            Este valor corresponde al "Secreto del cliente" creado en Google Cloud Console.
        */
        opciones.ClientSecret = builder.Configuration["GoogleSecretId"]!;
    });

/*
    Se configuran opciones adicionales para la cookie de autenticación.
    Identity usa cookies para mantener la sesión iniciada del usuario.
*/
builder.Services.PostConfigure<CookieAuthenticationOptions>(
    IdentityConstants.ApplicationScheme,
    opciones =>
    {
        opciones.LoginPath = "/Identity/Account/Login";
        opciones.AccessDeniedPath = "/Identity/Account/AccessDenied";
    });

//******************** Configurar la autenticación *********************************
builder.Services.AddDefaultIdentity<IdentityUser>(options =>
{
    // Requisitos de la contraseña
    options.Password.RequireDigit = true; // Requiere dígitos
    options.Password.RequireLowercase = true; // Requiere minúsculas
    options.Password.RequireUppercase = true; // Requiere mayúsculas
    options.Password.RequireNonAlphanumeric = true; // Requiere caracteres especiales
    options.Password.RequiredLength = 8; // Longitud mínima de 8 caracteres

    // No requerimos la confirmación de cuenta para iniciar sesión
    options.SignIn.RequireConfirmedAccount = false;

    // Configuramos la validación de correo
    options.User.RequireUniqueEmail = true;
})
    //****************************soporte para roles ****************************
    .AddRoles<IdentityRole>()
    //*******************************************************************************

    .AddEntityFrameworkStores<ApplicationDbContext>();
//*******************************************************************************
builder.Services.AddScoped<ServicioPermisos>();

// Configurar la sesion para mantener el estado del usuario
builder.Services.AddSession(options =>
{
    //configurar la sesion para un lapso de tiempo de 30 minutos
    options.IdleTimeout = TimeSpan.FromMinutes(30);
    options.Cookie.HttpOnly = true;
    options.Cookie.IsEssential = true;
});

var app = builder.Build();
app.UseSession(); // Usar la sesión
//************** Aplicar Migraciones Automáticamente **********************
using (var scope = app.Services.CreateScope())
{
    var services = scope.ServiceProvider;
    try
    {
        var context = services.GetRequiredService<ApplicationDbContext>();
        await context.Database.MigrateAsync(); // Aplica las migraciones pendientes
    }
    catch (Exception ex)
    {
        // Registra errores en el log en caso de que falle
        var logger = services.GetRequiredService<ILogger<Program>>();
        logger.LogError(ex, "An error occurred while migrating the database.");
    }
}
//***********************************************************************

//************* Crear los roles al iniciar la aplicación ***********************
// Llama a la clase RolesUsuarios para crear los roles que falten
using (var scope = app.Services.CreateScope())
{
    var services = scope.ServiceProvider;
    try
    {
        await RolesUsuarios.InitializeRoles(services);
    }
    catch (Exception ex)
    {
        var logger = services.GetRequiredService<ILogger<Program>>();
        logger.LogError(ex, "Ocurrió un error al inicializar los roles y usuarios semilla.");
    }
}
//***********************************************************************************

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.UseMigrationsEndPoint();
}
else
{
    app.UseExceptionHandler("/Home/Error");
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseRouting();

app.UseAuthentication();
app.UseAuthorization();

app.MapStaticAssets();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();

app.MapRazorPages()
   .WithStaticAssets();

app.Run();
