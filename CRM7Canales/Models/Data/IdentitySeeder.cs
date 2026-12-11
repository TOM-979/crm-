using Microsoft.AspNetCore.Identity;

namespace CRM7Canales.Data
{
    public static class IdentitySeeder
    {
        public static async Task SeedAsync(
            IServiceProvider serviceProvider)
        {
            var roleManager =
                serviceProvider.GetRequiredService<RoleManager<IdentityRole>>();

            var userManager =
                serviceProvider.GetRequiredService<UserManager<IdentityUser>>();

            // CREAR ROLES

            string[] roles =
            {
                "Administrador",
                "Vendedor"
            };

            foreach (var role in roles)
            {
                if (!await roleManager.RoleExistsAsync(role))
                {
                    await roleManager.CreateAsync(
                        new IdentityRole(role));
                }
            }

            // USUARIO ADMINISTRADOR INICIAL
            // Se toma de la configuración (user secrets o variables de entorno), nunca del código.

            var configuracion =
                serviceProvider.GetRequiredService<IConfiguration>();

            var logger = serviceProvider
                .GetRequiredService<ILoggerFactory>()
                .CreateLogger("IdentitySeeder");

            string? email = configuracion["Admin:Email"];
            string? password = configuracion["Admin:Password"];

            if (string.IsNullOrWhiteSpace(email) ||
                string.IsNullOrWhiteSpace(password))
            {
                if (!userManager.Users.Any())
                {
                    logger.LogWarning(
                        "No hay usuarios. Configura Admin:Email y Admin:Password para crear el administrador.");
                }

                return;
            }

            if (await userManager.FindByEmailAsync(email) != null)
                return;

            var usuario = new IdentityUser
            {
                UserName = email,
                Email = email,
                EmailConfirmed = true
            };

            var resultado =
                await userManager.CreateAsync(usuario, password);

            if (!resultado.Succeeded)
            {
                logger.LogWarning(
                    "No se pudo crear el administrador: {Errores}",
                    string.Join(" ", resultado.Errors.Select(e => e.Description)));

                return;
            }

            await userManager.AddToRoleAsync(
                usuario,
                "Administrador");
        }
    }
}
