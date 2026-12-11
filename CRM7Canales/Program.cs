
using CRM7Canales.Models.Data;
using CRM7Canales.Services;
using CRM7Canales.Services.TuPlus;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// MVC
builder.Services.AddControllersWithViews();

// Servicios HTTP
builder.Services.AddHttpClient<WhatsAppService>();
builder.Services.AddScoped<EmailService>();
builder.Services.AddHttpClient<N8nService>();

// Campañas programadas
builder.Services.AddHostedService<CampanaProgramadaService>();

// Cotizaciones de la web Tu Plus (se leen desde el ERP)
builder.Services.AddHttpClient<ClienteErp>(http => http.Timeout = TimeSpan.FromSeconds(60))
    .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false })
    .RedactLoggedHeaders(new[] { "X-Api-Key" });
builder.Services.AddScoped<ImportadorCotizaciones>();
builder.Services.AddHostedService<SincronizacionCotizacionesService>();

// Base de datos SQL Server
builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlServer(
        builder.Configuration.GetConnectionString("DefaultConnection")));

// Autenticación y seguridad de usuarios
builder.Services.AddIdentity<IdentityUser, IdentityRole>(options =>
{
    // Requisitos de contraseña
    options.Password.RequiredLength = 10;
    options.Password.RequireDigit = true;
    options.Password.RequireUppercase = true;
    options.Password.RequireLowercase = true;
    options.Password.RequireNonAlphanumeric = true;

    // Correo único
    options.User.RequireUniqueEmail = true;

    // Bloqueo por intentos fallidos
    options.Lockout.AllowedForNewUsers = true;
    options.Lockout.MaxFailedAccessAttempts = 5;
    options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
})
.AddEntityFrameworkStores<ApplicationDbContext>()
.AddDefaultTokenProviders();

// Configuración de cookies de autenticación
builder.Services.ConfigureApplicationCookie(options =>
{
    options.LoginPath = "/Cuenta/Login";
    options.AccessDeniedPath = "/Cuenta/AccesoDenegado";

    options.Cookie.Name = "CRM7Canales.Auth";
    options.Cookie.HttpOnly = true;
    options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
    options.Cookie.SameSite = SameSiteMode.Lax;
    options.Cookie.IsEssential = true;

    options.ExpireTimeSpan = TimeSpan.FromMinutes(30);
    options.SlidingExpiration = true;

    // Las rutas /api responden con un código de error en vez de redirigir al inicio de sesión.
    options.Events.OnRedirectToLogin = context => Redirigir(context, StatusCodes.Status401Unauthorized);
    options.Events.OnRedirectToAccessDenied = context => Redirigir(context, StatusCodes.Status403Forbidden);

    static Task Redirigir(
        Microsoft.AspNetCore.Authentication.RedirectContext<Microsoft.AspNetCore.Authentication.Cookies.CookieAuthenticationOptions> context,
        int codigoApi)
    {
        if (context.Request.Path.StartsWithSegments("/api"))
            context.Response.StatusCode = codigoApi;
        else
            context.Response.Redirect(context.RedirectUri);

        return Task.CompletedTask;
    }
});

var app = builder.Build();

// Manejo de errores y HTTPS
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();

app.UseRouting();

// Autenticación y autorización
app.UseAuthentication();
app.UseAuthorization();

// Rutas MVC
app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

// Inicializar roles y usuarios
using (var scope = app.Services.CreateScope())
{
    var services = scope.ServiceProvider;
    await CRM7Canales.Data.IdentitySeeder.SeedAsync(services);
}

app.Run();
