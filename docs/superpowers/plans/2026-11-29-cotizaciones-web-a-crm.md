# Cotizaciones web → CRM Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Cada cotización de la web Tu Plus aparece en CRM7 Canales como contacto "Interesado", que puede marcarse como "Cliente".

**Architecture:** El ERP expone una consulta de solo lectura protegida con clave. Una tarea en segundo plano del CRM la consulta cada 60 segundos e importa sin duplicar.

**Tech Stack:** ASP.NET Core 8, EF Core 8 (PostgreSQL en el ERP, SQL Server en el CRM), xUnit.

**Spec:** `docs/superpowers/specs/2026-11-29-cotizaciones-web-a-crm-design.md`

**Rutas:** `CRM` = `C:\Proyectos-Tuplus\CRM7Canales`; `ERP` = `C:\Proyectos-Tuplus\TUPLUS-ERP-v3\tuplus-erp`.

## Global Constraints

- Sin partners, cobro en línea, registro en la web, campañas automáticas ni publicación del CRM. La web no se modifica.
- `Tipo` vale exactamente `Interesado` o `Cliente`; es independiente de `Estado`. Un `Cliente` no retrocede. Contactos actuales: sin tipo.
- Contactos importados: `AceptaComunicaciones = false`, `Estado = "Activo"`, sin segmento y sin disparar automatizaciones.
- Claves: `TuPlus:ApiKey` solo en user secrets o variables de entorno; `Integracion__ApiKey` solo en variables de entorno. Nunca en archivos versionados ni en registros.
- Textos en español.
- `CRM7Canales/Program.cs` no es UTF-8: editarlo con un comando que conserve la codificación (Latin-1) y finales CRLF.
- Git: en cada repo trabajar en la rama `feature/cotizaciones-web` (CRM) y `feature/integracion-crm` (ERP). El ERP tiene cambios sin confirmar del usuario: agregar solo los archivos de cada tarea, por nombre; nunca `git add -A`, `stash`, `checkout --` ni `reset`.
- No hacer `push` ni desplegar sin autorización del usuario.

## Review Focus

1. Editar un contacto desde el formulario no debe borrar su `Tipo` (Tarea 3).
2. `+51 916 828 870` y `916828870` son la misma persona (Tarea 2).
3. Si la base del ERP se recrea y los ids vuelven a empezar, las cotizaciones nuevas igual entran (Tarea 2).
4. Si falla el guardado en el CRM, la cotización se reintenta en el siguiente ciclo (Tarea 2).
5. Contactos sin correo o sin teléfono nunca coinciden entre sí por el campo vacío (Tarea 2).

---

### Task 1: Consulta de integración en el ERP

**Files (en `ERP`):**
- Create: `backend/TuPlus.Erp.Api/Controllers/IntegracionController.cs`
- Modify: `backend/TuPlus.Erp.Api/Contracts/` (archivo que declara `CotizacionVm`), `backend/TuPlus.Erp.Api/Program.cs` (límite de intentos), `docker-compose.yml`, `.env.example`, `DESPLIEGUE.md`
- Test: `backend/TuPlus.Erp.Api.Tests/IntegracionTests.cs` (seguir el montaje SQLite de `CotizacionesPublicasTests.cs`)

**Interfaces:**
- Produces: `GET /api/integracion/cotizaciones?despuesDe=<int, 0 por defecto>`, cabecera `X-Api-Key`. Respuesta `200 { "estado": "correcto", "cotizaciones": [ { id, nombre, email, telefono, proyecto, total, notas, creadoEn } ] }`, `Id > despuesDe`, orden ascendente por id, máximo 100. `creadoEn` en UTC con `Z`.
- `public record CotizacionIntegracionVm(int Id, string Nombre, string Email, string Telefono, string Proyecto, decimal Total, string Notas, DateTime CreadoEn);`
- `IntegracionController(AppDbContext db, IConfiguration config)`, método `Task<IActionResult> Cotizaciones([FromQuery] int despuesDe = 0)`, sin `[Authorize]`.

- [ ] **Step 1:** `git switch -c feature/integracion-crm`
- [ ] **Step 2: Pruebas que fallan** (clave de prueba: 40 caracteres `a`):
  - `SinClaveConfigurada_Responde401`: config vacía, cabecera cualquiera → 401.
  - `ClaveConfiguradaCorta_Responde401`: clave configurada de 31 caracteres, misma cabecera → 401.
  - `SinCabecera_Responde401` y `ClaveIncorrecta_Responde401`.
  - `ClaveCorrecta_DevuelveSoloPosterioresEnOrden`: ids 1,2,3 y `despuesDe=1` → `[2,3]`.
  - `ClaveCorrecta_LimitaA100`: 105 cotizaciones → 100, la primera con id 1.
- [ ] **Step 3:** `dotnet test backend/TuPlus.Erp.Api.Tests` → FAIL (no existe `IntegracionController`).
- [ ] **Step 4:** Implementar. Comparar la clave con `CryptographicOperations.FixedTimeEquals` sobre los SHA-256 de ambas; `Integracion:ApiKey` con menos de 32 caracteres cuenta como no configurada. Añadir la política `integracion` (60 por minuto por IP, mismo patrón que `cotizaciones`) y aplicarla con `[EnableRateLimiting("integracion")]`.
- [ ] **Step 5:** En `docker-compose.yml` (servicio `api`) añadir `Integracion__ApiKey: ${INTEGRACION_API_KEY:-}`; en `.env.example`, `INTEGRACION_API_KEY=` con comentario (mínimo 32 caracteres); en `DESPLIEGUE.md`, la variable `Integracion__ApiKey` de Render.
- [ ] **Step 6:** `dotnet test backend/TuPlus.Erp.Api.Tests` → todas PASS, incluidas las anteriores.
- [ ] **Step 7:** Commit solo de esos archivos: `feat: consulta de cotizaciones para el CRM`. Si alguno ya tenía cambios sin confirmar, parar y avisar.

### Task 2: Importación en el CRM

**Files (en `CRM`):**
- Create: `CRM7Canales/Models/CotizacionRecibida.cs`, `CRM7Canales/Services/TuPlus/CotizacionErp.cs`, `.../TuPlus/ImportadorCotizaciones.cs`, `.../TuPlus/ClienteErp.cs`, `.../TuPlus/SincronizacionCotizacionesService.cs`, migración `AgregarCotizacionesRecibidas`
- Modify: `Models/Contacto.cs`, `Models/Data/ApplicationDbContext.cs`, `Program.cs`, `appsettings.json` (solo `"TuPlus": { "ApiUrl": "" }`), `CRM7Canales.sln`
- Test: `CRM7Canales.Tests/CRM7Canales.Tests.csproj` (net8.0, xUnit como en el ERP, `Microsoft.EntityFrameworkCore.Sqlite` 8.0.26), `ImportadorCotizacionesTests.cs`, `SincronizacionTests.cs`

**Interfaces:**
- Consumes: el `GET` de la Task 1.
- Produces:
  - `Contacto.Tipo`: `string?`, `[StringLength(20)]`.
  - `CotizacionRecibida { int Id; int ErpId; int? ContactoId; Contacto? Contacto; string Proyecto /*120*/; decimal TotalUsd /*18,2*/; DateTime Fecha /*UTC*/ }`; índice único `(ErpId, Fecha)`; borrar el contacto pone `ContactoId` en null. `DbSet<CotizacionRecibida> CotizacionesRecibidas`.
  - `record CotizacionErp(int Id, string Nombre, string Email, string Telefono, string Proyecto, decimal Total, string Notas, DateTime CreadoEn)`
  - `record ResultadoImportacion(int Nuevas, int? PrimerIdFallido)`
  - `ImportadorCotizaciones(ApplicationDbContext db, ILogger<ImportadorCotizaciones> log)`: `Task<ResultadoImportacion> ImportarAsync(IReadOnlyList<CotizacionErp> cotizaciones, CancellationToken ct = default)`
  - `ClienteErp(HttpClient http, IConfiguration config)`: `bool Configurado`; `Task<IReadOnlyList<CotizacionErp>> ObtenerAsync(int despuesDe, CancellationToken ct)`
  - `SincronizacionCotizacionesService.SincronizarAsync(Func<int, CancellationToken, Task<IReadOnlyList<CotizacionErp>>> obtener, Func<IReadOnlyList<CotizacionErp>, CancellationToken, Task<ResultadoImportacion>> importar, int cursor, CancellationToken ct)` → `Task<int>` (nuevo cursor), `static`.

**Reglas de importación:**
- Ya recibida = mismo `(ErpId, Fecha)`; se omite aunque su contacto se haya borrado.
- Buscar contacto: por correo (sin espacios, sin distinguir mayúsculas); si no, por teléfono comparando solo dígitos, iguales o `"51" + 9 dígitos` frente a esos 9. Un valor vacío no se busca. Si hay varios, el de menor id.
- Existente: completar solo `Telefono`, `Email`, `Empresa` vacíos; `Tipo` vacío pasa a `Interesado`; nada más cambia.
- Nuevo: nombre completo en `Nombre`; vacío → `Sin nombre`; `FechaRegistro` = `CreadoEn` en hora local.
- `Empresa`: texto de `Notas` entre el prefijo `Empresa: ` y el primer ` | `; vacío → null.
- Nombre, empresa y proyecto largos se recortan. Teléfono de más de 20 o correo de más de 150 caracteres quedan vacíos (un correo recortado no sirve).
- Un `SaveChanges` por cotización (contacto y cotización juntos). Si falla: registrar solo el id, limpiar el `ChangeTracker`, seguir, y devolver el menor id fallido.

**Sincronización:**
- El cursor vive en memoria y empieza en 0 en cada arranque (relee todo; la importación omite lo ya recibido).
- Pide páginas hasta recibir menos de 100. Sin fallos, el nuevo cursor es `max(0, mayorIdVisto - 50)`; con fallos, `max(0, PrimerIdFallido - 1)`; sin resultados, el mismo cursor.
- Ciclo cada 60 s, con un scope por ciclo. Toda excepción (salvo cancelación) se registra y no detiene el servicio ni la aplicación.
- `Configurado` exige `TuPlus:ApiKey` y `TuPlus:ApiUrl` absoluta, `https` (o `http` solo en loopback). Sin eso se registra una vez y no se consulta. `HttpClient`: tiempo límite 60 s, sin redirecciones.

- [ ] **Step 1:** `git switch -c feature/cotizaciones-web`. Crear el proyecto de pruebas, referenciar el CRM y añadirlo a la solución.
- [ ] **Step 2: Pruebas que fallan** (`ImportadorCotizacionesTests`, SQLite en memoria):
  - `PersonaNueva_CreaInteresadoSinAutorizacion`: `Tipo=="Interesado"`, `!AceptaComunicaciones`, `Estado=="Activo"`, `Segmento==null`, `Empresa=="Acme"` desde `Empresa: Acme | País: Perú (PE) | hola`, y una `CotizacionRecibida`.
  - `MismaCotizacionDosVeces_NoDuplica`: segunda pasada `Nuevas==0`.
  - `MismoCorreoOtraMayuscula_ReutilizaContacto`: 1 contacto, 2 cotizaciones, también dentro del mismo lote.
  - `TelefonoConPrefijo_ReutilizaContacto`: existente `916828870`, llega `+51 916 828 870` con otro correo → 1 contacto.
  - `CamposVacios_NoCoinciden`: contacto sin correo ni teléfono, llega cotización con ambos vacíos → 2 contactos.
  - `Existente_SoloCompletaVacios_YClienteNoRetrocede`.
  - `ContactoBorrado_NoReaparece_PeroCotizacionNuevaSi`.
  - `IdsReiniciados_ImportaPorFecha`: mismo `ErpId`, otra `CreadoEn` → `Nuevas==1`.
  - `DatosLargos_SeAjustan`: nombre de 120 → 100; teléfono de 30 → null.
- [ ] **Step 3:** (`SincronizacionTests`, con funciones falsas):
  - `RecorrePaginas`: 100 y luego 3 → dos peticiones, cursor 53 (ids 1–103).
  - `ConFallo_CursorVuelveAntesDelFallido`: `PrimerIdFallido=7` → 6.
  - `SinResultados_ConservaCursor`: 40 → 40.
- [ ] **Step 4:** `dotnet test CRM7Canales.Tests` → FAIL (tipos inexistentes).
- [ ] **Step 5:** Implementar modelo, importador, cliente y servicio; registrar en `Program.cs`.
- [ ] **Step 6:** `dotnet test CRM7Canales.Tests` → PASS.
- [ ] **Step 7:** `dotnet ef migrations add AgregarCotizacionesRecibidas --project CRM7Canales`; confirmar que `Up` solo añade la columna `Tipo` y la tabla nueva con sus índices.
- [ ] **Step 8:** Commit: `feat: importar cotizaciones de la web como contactos`.

### Task 3: Pantalla de contactos

**Files (en `CRM`):**
- Modify: `CRM7Canales/Controllers/ContactosController.cs`, `Views/Contactos/Index.cshtml`, `Views/Contactos/Details.cshtml`
- Test: `CRM7Canales.Tests/ContactosTipoTests.cs`

**Interfaces:**
- Consumes: `Contacto.Tipo`, `CotizacionesRecibidas` (Task 2).
- Produces: `Index(string? buscar, string? estado, string? segmento, string? comunicacion, string? tipo)`; `[HttpPost, ValidateAntiForgeryToken] Task<IActionResult> MarcarCliente(int id)`; `Details` deja en `ViewBag.Cotizaciones` la `List<CotizacionRecibida>` del contacto, más reciente primero.

- [ ] **Step 1: Pruebas que fallan** (controlador con SQLite y `TempData` de prueba):
  - `Editar_ConservaTipo`: contacto `Cliente`, `Edit` con un objeto sin `Tipo` → sigue `Cliente`.
  - `MarcarCliente_CambiaTipo`; id inexistente → `NotFoundResult`.
  - `Index_FiltraPorTipo`: `tipo="Interesado"` → solo esos.
  - `Details_IncluyeCotizacionesRecientesPrimero`.
- [ ] **Step 2:** `dotnet test CRM7Canales.Tests` → FAIL.
- [ ] **Step 3:** Implementar el controlador (`Edit` copia `Tipo` desde `contactoAnterior`).
- [ ] **Step 4:** Vistas, con las clases ya existentes: filtro "Tipo" (Todos, Interesado, Cliente); columna "Tipo" (`—` si está vacío; ajustar `colspan` a 9 y la rejilla de filtros); botón **Marcar como cliente** (formulario POST con confirmación, oculto si ya es `Cliente`); en el detalle, tipo y tabla de cotizaciones (fecha local `dd/MM/yyyy HH:mm`, proyecto, total USD), o "Sin cotizaciones web".
- [ ] **Step 5:** `dotnet test CRM7Canales.Tests` y `dotnet build CRM7Canales.sln` → PASS sin errores.
- [ ] **Step 6:** Commit: `feat: tipo de contacto y cotizaciones en Contactos`.

### Task 4: Prueba completa en local

**Files:** Modify: `CRM/docs/superpowers/specs/...-design.md` (marcar "aprobado"; anotar la regla del correo largo).

No usar la web ni el ERP publicados, ni la base real del CRM.

- [ ] **Step 1:** Abrir Docker Desktop (si no arranca, avisar). En `ERP`, usar un `.env` local con claves de prueba e `INTEGRACION_API_KEY` generada (si ya existe `.env`, no sobrescribirlo: pasar las variables al proceso). `docker compose up -d --build`.
- [ ] **Step 2:** `GET http://localhost:8080/api/integracion/cotizaciones` sin clave y con clave falsa → 401; con la correcta → 200.
- [ ] **Step 3:** Preparar una base de prueba: `ConnectionStrings__DefaultConnection=Server=.\SQLEXPRESS;Database=CRM7CanalesDB_Prueba;Trusted_Connection=True;TrustServerCertificate=True`, y `dotnet ef database update --project CRM7Canales`.
- [ ] **Step 4:** Arrancar el CRM (perfil `https`) con esa conexión, `TuPlus__ApiUrl=http://localhost:8080` y `TuPlus__ApiKey`. Arrancar la web (`C:\Proyectos-Tuplus\TUPLUS`) con `TUPLUS_API_PROXY_TARGET=http://127.0.0.1:8080` y comprobar que el envío llega al ERP local antes de enviar.
- [ ] **Step 5:** Enviar una cotización de prueba → en menos de 2 minutos aparece como Interesado. Repetir con el mismo correo → 1 contacto, 2 cotizaciones. Marcar como cliente, enviar otra → sigue Cliente.
- [ ] **Step 6:** Detener el ERP un ciclo → el CRM sigue respondiendo y registra el error; al volver, importa.
- [ ] **Step 7:** Apagar lo arrancado, commit del documento e informar resultados, con los pasos de publicación pendientes de autorización: subir el ERP, crear `Integracion__ApiKey` en Render, `dotnet user-secrets set "TuPlus:ApiKey" ...`, `TuPlus:ApiUrl = https://tuplusadminpanel.onrender.com` y aplicar la migración a la base real.
