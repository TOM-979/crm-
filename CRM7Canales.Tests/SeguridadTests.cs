using CRM7Canales.Controllers;
using CRM7Canales.Data;
using CRM7Canales.Models.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace CRM7Canales.Tests;

public sealed class SeguridadTests
{
    // Solo el inicio de sesión y el webhook de Meta son públicos.
    [Fact]
    public void TodoControlador_ExigeSesion_SalvoLosPublicos()
    {
        var publicos = new[] { typeof(CuentaController), typeof(WebhookController) };

        var abiertos = typeof(CuentaController).Assembly.GetTypes()
            .Where(t => !t.IsAbstract && typeof(ControllerBase).IsAssignableFrom(t))
            .Except(publicos)
            .Where(t => !t.IsDefined(typeof(AuthorizeAttribute), true))
            .Select(t => t.Name);

        Assert.Empty(abiertos);
    }

    [Fact]
    public void Appsettings_NoContieneSecretos()
    {
        var carpeta = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(carpeta.FullName, "CRM7Canales.sln")))
            carpeta = carpeta.Parent!;

        var config = new ConfigurationBuilder()
            .AddJsonFile(Path.Combine(carpeta.FullName, "CRM7Canales", "appsettings.json"))
            .Build();

        // Solo se comprueba si hay valor, para no mostrar el secreto si la prueba falla.
        foreach (var clave in new[]
        {
            "WhatsApp:AccessToken", "WhatsApp:WebhookVerifyToken", "WhatsApp:AppSecret",
            "TuPlus:ApiKey", "Admin:Password"
        })
        {
            Assert.True(string.IsNullOrEmpty(config[clave]), $"{clave} no debe estar en appsettings.json");
        }
    }

    private static async Task<List<(string Email, bool EsAdmin)>> Sembrar(Dictionary<string, string?> ajustes)
    {
        using var conexion = new SqliteConnection("DataSource=:memory:");
        conexion.Open();

        var servicios = new ServiceCollection();
        servicios.AddLogging();
        servicios.AddSingleton<IConfiguration>(new ConfigurationBuilder().AddInMemoryCollection(ajustes).Build());
        servicios.AddDbContext<ApplicationDbContext>(o => o.UseSqlite(conexion));
        servicios.AddIdentityCore<IdentityUser>(o => o.Password.RequiredLength = 10)
            .AddRoles<IdentityRole>()
            .AddEntityFrameworkStores<ApplicationDbContext>();

        using var proveedor = servicios.BuildServiceProvider();
        using var ambito = proveedor.CreateScope();
        await ambito.ServiceProvider.GetRequiredService<ApplicationDbContext>().Database.EnsureCreatedAsync();

        await IdentitySeeder.SeedAsync(ambito.ServiceProvider);
        await IdentitySeeder.SeedAsync(ambito.ServiceProvider);

        var usuarios = ambito.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();
        var resultado = new List<(string, bool)>();
        foreach (var u in usuarios.Users.ToList())
            resultado.Add((u.Email!, await usuarios.IsInRoleAsync(u, "Administrador")));
        return resultado;
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData("jefa@ejemplo.com", null)]
    [InlineData(null, "ClaveDePrueba-2026")]
    [InlineData("jefa@ejemplo.com", "corta")]
    public async Task SinAdministradorValidoConfigurado_NoCreaUsuarios(string? email, string? clave) =>
        Assert.Empty(await Sembrar(new() { ["Admin:Email"] = email, ["Admin:Password"] = clave }));

    [Fact]
    public async Task ConAdministradorConfigurado_LoCreaUnaVez()
    {
        var usuarios = await Sembrar(new()
        {
            ["Admin:Email"] = "jefa@ejemplo.com",
            ["Admin:Password"] = "ClaveDePrueba-2026"
        });

        var u = Assert.Single(usuarios);
        Assert.Equal("jefa@ejemplo.com", u.Email);
        Assert.True(u.EsAdmin);
    }
}
