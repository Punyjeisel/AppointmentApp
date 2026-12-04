# AppointmentApp — instrucciones para OpenCode

## Fuentes de verdad

- Lee `PROJECT.md` antes de cambiar requisitos o reglas de negocio; `PLAN.md` contiene el estado real y las prioridades actuales.
- Para el flujo de mentoría, respeta `.opencode/skill/socratic-code-mentor/SKILL.md`: el usuario escribe la lógica principal de `Core`; el agente puede encargarse de pruebas, integración y entorno.
- Antes de una implementación importante, inspecciona el código y presenta un plan breve; cambia `PROJECT.md` solo con aprobación cuando cambien los requisitos.

## Estructura y ejecución

- `src/Core` contiene entidades, DTOs, reglas de disponibilidad, interfaces, `AppointmentDbContext` y migraciones EF Core; `src/Presentacion` contiene la API, DI, controladores, correo, recordatorios y el frontend servido por `wwwroot`.
- La solución `AppointmentApp.sln` incluye los proyectos `Core`, `Presentacion` y `tests/AppointmentApp.Tests`; todos apuntan a `net10.0`.
- PostgreSQL es obligatorio para la aplicación: `Program.cs` registra `UseNpgsql` con `ConnectionStrings:DefaultConnection`. Las pruebas usan `UseInMemoryDatabase` y no necesitan PostgreSQL.
- La configuración local con credenciales está en `src/Presentacion/appsettings.Development.json`, que está ignorado por Git. Nunca copies credenciales a archivos versionados; usa configuración local o secretos.

## Comandos verificados

Desde la raíz:

```text
dotnet restore AppointmentApp.sln
dotnet build AppointmentApp.sln
dotnet test AppointmentApp.sln
dotnet test tests/AppointmentApp.Tests/AppointmentApp.Tests.csproj --filter FullyQualifiedName~AvailabilityServiceTests
dotnet run --project src/Presentacion/AppointmentApp.Presentacion.csproj
dotnet ef database update --project src/Core/AppointmentApp.Core.csproj --startup-project src/Presentacion/AppointmentApp.Presentacion.csproj
powershell -ExecutionPolicy Bypass -File scripts/start-quick-tunnel.ps1
```

Desde `frontend/`:

```text
npm ci
npm run lint
npm run build
npm run dev
```

- La secuencia de verificación del frontend es `lint` y luego `build`; `npm run build` ejecuta `tsc -b` antes de Vite.
- Vite proxifica `/api` y `/health` a `http://localhost:5000`. El backend permite los orígenes locales `3000` y `5173`.
- El build de Vite genera `frontend/dist`; no hay script que lo copie automáticamente a `src/Presentacion/wwwroot`, aunque la API sirve ese `wwwroot` y hace fallback a `index.html`.
- En Windows, si el SDK no está en PATH, agrega `$HOME\.dotnet`; si Linux/WSL falla por ICU, define `DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=1`.
- No ejecutes `dotnet build` en paralelo con `dotnet test`: ambos escriben los mismos artefactos de `obj` y pueden producir `CS2012` por bloqueo de archivos.
- Para pruebas públicas sin dominio, inicia primero la API y luego `scripts/start-quick-tunnel.ps1`; Cloudflare mostrará una URL temporal `trycloudflare.com`.

## API y reglas que no deben perderse

- El controlador principal está en `src/Presentacion/Controllers/AppointmentsController.cs`: `GET /health`, consulta de slots, creación, listado, consulta por correo, validación de correo, cancelación y reprogramación.
- Las citas duran 60 minutos; se exige una hora de anticipación y como máximo 30 días. Se permiten reservas el mismo día, pero no duplicadas ni superpuestas.
- Cancelar requiere al menos 2 horas; reprogramar requiere al menos 24 horas. Estas validaciones deben permanecer en el servidor.
- Usa `America/Santo_Domingo` de forma coherente; no dependas de la zona horaria local del servidor.
- Los horarios semilla actuales son lunes-viernes `09:00-17:00`, sábado `09:00-13:00` y domingo cerrado. No los cambies como si fueran requisitos generales sin revisar `PROJECT.md`.
- El correo de confirmación y el recordatorio son servicios separados de la reserva; un fallo de correo no debe deshacer una cita.

## Riesgos conocidos del estado actual

- Cancelación y reprogramación ya comprueban el correo y la reprogramación actualiza la misma cita; la gestión por correo sigue sin ser autenticación fuerte.
- La razón y descripción de cancelación se recopilan en la solicitud, pero no se persisten por decisión de `PROJECT.md`.
- `src/Presentacion/appsettings.Development.json` puede contener secretos locales reales aunque esté ignorado: no lo leas en diffs públicos ni lo versionees.
