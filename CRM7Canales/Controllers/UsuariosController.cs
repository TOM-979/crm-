
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Threading.Tasks;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CRM7Canales.Controllers
{
    [Authorize(Roles = "Administrador")]
    public class UsuariosController : Controller
    {
        private readonly UserManager<IdentityUser> _userManager;
        private readonly RoleManager<IdentityRole> _roleManager;

        // Roles autorizados en el CRM
        private static readonly string[] RolesPermitidos =
        {
            "Administrador",
            "Vendedor"
        };

        public UsuariosController(
            UserManager<IdentityUser> userManager,
            RoleManager<IdentityRole> roleManager)
        {
            _userManager = userManager;
            _roleManager = roleManager;
        }

        // =====================================================
        // VALIDACIONES DE SEGURIDAD
        // =====================================================

        private bool RolValido(string? rol)
        {
            return !string.IsNullOrWhiteSpace(rol) &&
                   RolesPermitidos.Contains(
                       rol,
                       StringComparer.OrdinalIgnoreCase);
        }

        private async Task<bool> EsUltimoAdministradorAsync(
            IdentityUser usuario)
        {
            var administradores =
                await _userManager.GetUsersInRoleAsync("Administrador");

            return administradores.Count <= 1 &&
                   administradores.Any(x => x.Id == usuario.Id);
        }

        private void AgregarErroresIdentity(
            IdentityResult resultado)
        {
            foreach (var error in resultado.Errors)
            {
                ModelState.AddModelError(
                    "",
                    error.Description);
            }
        }

        private bool EsMiCuenta(IdentityUser usuario)
        {
            return usuario.Id == _userManager.GetUserId(User);
        }

        // =====================================================
        // LISTADO DE USUARIOS
        // =====================================================

        public async Task<IActionResult> Index(string? buscar)
        {
            var usuarios = _userManager.Users.AsQueryable();

            if (!string.IsNullOrWhiteSpace(buscar))
            {
                string termino = buscar.Trim();

                usuarios = usuarios.Where(x =>
                    (x.Email != null && x.Email.Contains(termino)) ||
                    (x.UserName != null && x.UserName.Contains(termino)));
            }

            var lista = await usuarios
                .OrderBy(x => x.Email)
                .ToListAsync();

            var datos = new List<UsuarioViewModel>();

            foreach (var usuario in lista)
            {
                var roles =
                    await _userManager.GetRolesAsync(usuario);

                bool activo =
                    usuario.LockoutEnd == null ||
                    usuario.LockoutEnd <= DateTimeOffset.UtcNow;

                datos.Add(new UsuarioViewModel
                {
                    Id = usuario.Id,
                    Email = usuario.Email ?? "",
                    Rol = roles.FirstOrDefault() ?? "Sin rol",
                    Activo = activo
                });
            }

            ViewBag.Buscar = buscar;

            return View(datos);
        }

        // =====================================================
        // CREAR USUARIO - GET
        // =====================================================

        [HttpGet]
        public IActionResult Create()
        {
            return View();
        }

        // =====================================================
        // CREAR USUARIO - POST
        // =====================================================

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(
            string email,
            string password,
            string rol)
        {
            email = email?.Trim() ?? "";

            if (string.IsNullOrWhiteSpace(email) ||
                !new EmailAddressAttribute().IsValid(email))
            {
                ModelState.AddModelError(
                    "",
                    "Ingresa un correo electrónico válido.");
            }

            if (string.IsNullOrWhiteSpace(password))
            {
                ModelState.AddModelError(
                    "",
                    "La contraseña es obligatoria.");
            }

            if (!RolValido(rol))
            {
                ModelState.AddModelError(
                    "",
                    "El rol seleccionado no está permitido.");
            }

            if (!ModelState.IsValid)
            {
                return View();
            }

            // Comprobar que el correo no exista
            var existente =
                await _userManager.FindByEmailAsync(email);

            if (existente != null)
            {
                ModelState.AddModelError(
                    "",
                    "Ya existe un usuario con ese correo.");

                return View();
            }

            // Comprobar que el rol exista
            if (!await _roleManager.RoleExistsAsync(rol))
            {
                ModelState.AddModelError(
                    "",
                    "El rol seleccionado no está registrado en el sistema.");

                return View();
            }

            var usuario = new IdentityUser
            {
                UserName = email,
                Email = email,
                EmailConfirmed = false,
                LockoutEnabled = true
            };

            // Crear usuario con contraseña protegida por Identity
            var resultado =
                await _userManager.CreateAsync(
                    usuario,
                    password);

            if (!resultado.Succeeded)
            {
                AgregarErroresIdentity(resultado);
                return View();
            }

            // Asignar rol
            var resultadoRol =
                await _userManager.AddToRoleAsync(
                    usuario,
                    rol);

            if (!resultadoRol.Succeeded)
            {
                await _userManager.DeleteAsync(usuario);

                AgregarErroresIdentity(resultadoRol);
                return View();
            }

            TempData["Mensaje"] =
                "Usuario creado correctamente.";

            return RedirectToAction(nameof(Index));
        }

        // =====================================================
        // EDITAR USUARIO - GET
        // =====================================================

        [HttpGet]
        public async Task<IActionResult> Edit(string id)
        {
            if (string.IsNullOrWhiteSpace(id))
                return NotFound();

            var usuario =
                await _userManager.FindByIdAsync(id);

            if (usuario == null)
                return NotFound();

            var roles =
                await _userManager.GetRolesAsync(usuario);

            var modelo = new UsuarioEditViewModel
            {
                Id = usuario.Id,
                Email = usuario.Email ?? "",
                Rol = roles.FirstOrDefault() ?? "Vendedor",
                Activo =
                    usuario.LockoutEnd == null ||
                    usuario.LockoutEnd <= DateTimeOffset.UtcNow
            };

            return View(modelo);
        }

        // =====================================================
        // EDITAR USUARIO - POST
        // =====================================================

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(
            UsuarioEditViewModel modelo)
        {
            modelo.Email = modelo.Email?.Trim() ?? "";

            if (string.IsNullOrWhiteSpace(modelo.Email) ||
                !new EmailAddressAttribute().IsValid(modelo.Email))
            {
                ModelState.AddModelError(
                    nameof(modelo.Email),
                    "Ingresa un correo electrónico válido.");
            }

            if (!RolValido(modelo.Rol))
            {
                ModelState.AddModelError(
                    nameof(modelo.Rol),
                    "El rol seleccionado no está permitido.");
            }

            if (!ModelState.IsValid)
                return View(modelo);

            var usuario =
                await _userManager.FindByIdAsync(modelo.Id);

            if (usuario == null)
                return NotFound();

            // Evitar duplicar correos
            var usuarioCorreo =
                await _userManager.FindByEmailAsync(modelo.Email);

            if (usuarioCorreo != null &&
                usuarioCorreo.Id != usuario.Id)
            {
                ModelState.AddModelError(
                    nameof(modelo.Email),
                    "Ese correo ya pertenece a otro usuario.");

                return View(modelo);
            }

            var rolesActuales =
                await _userManager.GetRolesAsync(usuario);

            string rolActual =
                rolesActuales.FirstOrDefault() ?? "";

            bool cambiaRol = !string.Equals(
                rolActual,
                modelo.Rol,
                StringComparison.OrdinalIgnoreCase);

            // No permitir quitar el último administrador
            if (cambiaRol &&
                rolActual == "Administrador" &&
                await EsUltimoAdministradorAsync(usuario))
            {
                ModelState.AddModelError(
                    "",
                    "No puedes cambiar el rol del último administrador del CRM.");

                return View(modelo);
            }

            // No permitir desactivar al último administrador
            bool estabaActivo =
                usuario.LockoutEnd == null ||
                usuario.LockoutEnd <= DateTimeOffset.UtcNow;

            if (estabaActivo &&
                !modelo.Activo &&
                await EsUltimoAdministradorAsync(usuario))
            {
                ModelState.AddModelError(
                    "",
                    "No puedes desactivar al último administrador del CRM.");

                return View(modelo);
            }

            // Actualizar correo y nombre de usuario
            usuario.Email = modelo.Email;
            usuario.UserName = modelo.Email;

            var resultado =
                await _userManager.UpdateAsync(usuario);

            if (!resultado.Succeeded)
            {
                AgregarErroresIdentity(resultado);
                return View(modelo);
            }

            // Actualizar rol si cambió
            if (cambiaRol)
            {
                if (rolesActuales.Any())
                {
                    var quitarRoles =
                        await _userManager.RemoveFromRolesAsync(
                            usuario,
                            rolesActuales);

                    if (!quitarRoles.Succeeded)
                    {
                        AgregarErroresIdentity(quitarRoles);
                        return View(modelo);
                    }
                }

                var agregarRol =
                    await _userManager.AddToRoleAsync(
                        usuario,
                        modelo.Rol);

                if (!agregarRol.Succeeded)
                {
                    AgregarErroresIdentity(agregarRol);
                    return View(modelo);
                }
            }

            // Activar o desactivar usuario
            if (modelo.Activo)
            {
                await _userManager.SetLockoutEndDateAsync(
                    usuario,
                    null);
            }
            else
            {
                await _userManager.SetLockoutEndDateAsync(
                    usuario,
                    DateTimeOffset.UtcNow.AddYears(100));
            }

            TempData["Mensaje"] =
                "Usuario actualizado correctamente.";

            return RedirectToAction(nameof(Index));
        }

        // =====================================================
        // CAMBIAR ESTADO DEL USUARIO
        // =====================================================

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CambiarEstado(string id)
        {
            var usuario =
                await _userManager.FindByIdAsync(id);

            if (usuario == null)
                return NotFound();

            // Evitar desactivar la propia cuenta
            if (EsMiCuenta(usuario))
            {
                TempData["Error"] =
                    "No puedes desactivar tu propia cuenta.";

                return RedirectToAction(nameof(Index));
            }

            bool activo =
                usuario.LockoutEnd == null ||
                usuario.LockoutEnd <= DateTimeOffset.UtcNow;

            if (activo)
            {
                if (await EsUltimoAdministradorAsync(usuario))
                {
                    TempData["Error"] =
                        "No puedes desactivar al último administrador.";

                    return RedirectToAction(nameof(Index));
                }

                await _userManager.SetLockoutEndDateAsync(
                    usuario,
                    DateTimeOffset.UtcNow.AddYears(100));

                TempData["Mensaje"] =
                    "Usuario desactivado correctamente.";
            }
            else
            {
                await _userManager.SetLockoutEndDateAsync(
                    usuario,
                    null);

                TempData["Mensaje"] =
                    "Usuario activado correctamente.";
            }

            return RedirectToAction(nameof(Index));
        }

        // =====================================================
        // ELIMINAR USUARIO
        // =====================================================

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(string id)
        {
            var usuario =
                await _userManager.FindByIdAsync(id);

            if (usuario == null)
                return NotFound();

            // Evitar eliminar la propia cuenta
            if (EsMiCuenta(usuario))
            {
                TempData["Error"] =
                    "No puedes eliminar tu propia cuenta.";

                return RedirectToAction(nameof(Index));
            }

            // Evitar eliminar al último administrador
            var roles =
                await _userManager.GetRolesAsync(usuario);

            if (roles.Contains("Administrador") &&
                await EsUltimoAdministradorAsync(usuario))
            {
                TempData["Error"] =
                    "No puedes eliminar al último administrador del CRM.";

                return RedirectToAction(nameof(Index));
            }

            var resultado =
                await _userManager.DeleteAsync(usuario);

            if (!resultado.Succeeded)
            {
                TempData["Error"] =
                    "No se pudo eliminar el usuario.";

                return RedirectToAction(nameof(Index));
            }

            TempData["Mensaje"] =
                "Usuario eliminado correctamente.";

            return RedirectToAction(nameof(Index));
        }
    }

    // =========================================================
    // MODELOS PARA LAS VISTAS
    // =========================================================

    public class UsuarioViewModel
    {
        public string Id { get; set; } = "";

        public string Email { get; set; } = "";

        public string Rol { get; set; } = "";

        public bool Activo { get; set; }
    }

    public class UsuarioEditViewModel
    {
        public string Id { get; set; } = "";

        [Required(ErrorMessage = "El correo es obligatorio.")]
        [EmailAddress(ErrorMessage = "Ingresa un correo válido.")]
        public string Email { get; set; } = "";

        [Required(ErrorMessage = "Debes seleccionar un rol.")]
        public string Rol { get; set; } = "Vendedor";

        public bool Activo { get; set; } = true;
    }
}
