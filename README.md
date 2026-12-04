# AppointmentApp

AppointmentApp es una aplicación web para **reservar, reprogramar y cancelar citas** desde el celular o la computadora. Desarrollé la interfaz, la API y la base de datos, y desplegué la aplicación en un servidor propio.

**[Probar la demo](https://punnyserver.tailb33e70.ts.net/)** · Usa datos de prueba y no introduzcas correos de otras personas.

![Pantalla de AppointmentApp con los turnos disponibles para una fecha](docs/portafolio/01-horarios.png)

## Qué hace la aplicación

- Muestra los turnos disponibles y permite reservar citas de 60 minutos con entre 1 hora y 30 días de anticipación.
- Permite cancelar con al menos 2 horas de anticipación y reprogramar con al menos 24 horas.
- Envía por correo confirmaciones, cambios de horario, cancelaciones y recordatorios.

## Decisiones de implementación

- **Reservas simultáneas.** El servidor vuelve a comprobar la disponibilidad al registrar una cita. La creación está protegida para que dos solicitudes simultáneas no se queden con el mismo turno.
- **Reprogramación.** Se actualiza la cita existente en vez de cancelarla y crear otra, conservando su identidad y datos del cliente.
- **Notificaciones.** Si falla el envío del correo, la operación sobre la cita permanece guardada.
- **Un solo punto de entrada.** ASP.NET Core sirve la interfaz compilada desde `wwwroot` y expone la API en el mismo host.

**Tecnologías:** C#, ASP.NET Core Web API, Entity Framework Core, PostgreSQL, React, TypeScript y MailKit (Gmail SMTP).

<details>
<summary>Ver el flujo de reprogramación y el correo que recibe el cliente</summary>

![Pantalla Mis citas donde se seleccionan la nueva fecha y el nuevo horario](docs/portafolio/02-reprogramacion.png)

![Correo de reprogramación con el horario anterior y el nuevo](docs/portafolio/03-notificacion.png)

Las direcciones de correo se ocultaron en las capturas.

</details>

## Ejecutar en local

**Requisitos:** .NET SDK 10, PostgreSQL, Node.js con npm y una versión de `dotnet-ef` compatible con Entity Framework Core del proyecto.

1. Crea una base de datos y un usuario local de PostgreSQL. Configura la conexión `ConnectionStrings:DefaultConnection` en `src/Presentacion/appsettings.Development.json`. Usa `src/Presentacion/appsettings.json` como referencia de las claves de configuración. No subas contraseñas ni el archivo de configuración local a Git. Gmail SMTP es opcional para levantar la app.
2. Ejecuta las migraciones desde la raíz del repositorio:

   ```sh
   dotnet ef database update --project src/Core/AppointmentApp.Core.csproj --startup-project src/Presentacion/AppointmentApp.Presentacion.csproj
   ```

3. Compila la interfaz y cópiala a `wwwroot`.

   **PowerShell**

   ```powershell
   Push-Location frontend
   npm ci
   npm run build
   Pop-Location
   New-Item -ItemType Directory -Force src/Presentacion/wwwroot | Out-Null
   Copy-Item frontend/dist/* src/Presentacion/wwwroot -Recurse -Force
   ```

   **Bash**

   ```bash
   (cd frontend && npm ci && npm run build)
   mkdir -p src/Presentacion/wwwroot
   cp -R frontend/dist/. src/Presentacion/wwwroot/
   ```

4. Inicia la API en modo de desarrollo.

   **PowerShell**

   ```powershell
   $env:ASPNETCORE_ENVIRONMENT = "Development"
   dotnet run --project src/Presentacion/AppointmentApp.Presentacion.csproj --no-launch-profile --urls http://localhost:5000
   ```

   **Bash**

   ```bash
   ASPNETCORE_ENVIRONMENT=Development dotnet run --project src/Presentacion/AppointmentApp.Presentacion.csproj --no-launch-profile --urls http://localhost:5000
   ```

   Abre [la aplicación](http://localhost:5000), [Swagger](http://localhost:5000/swagger) o [el endpoint de salud](http://localhost:5000/health).

## Pruebas

La versión documentada pasó **27 pruebas unitarias**, incluidas las de disponibilidad, conflictos, cancelación, reprogramación y correo.

```sh
dotnet test AppointmentApp.sln
dotnet build AppointmentApp.sln
```

Para revisar la interfaz: en `frontend`, ejecuta `npm ci`, `npm run lint` y `npm run build`.

## Despliegue y alcance

Desplegué la aplicación en un servidor Linux propio y expuse la demo con Tailscale Funnel. Para reproducir ese acceso, con la app ya escuchando en el puerto 5000 y Tailscale conectado:

```sh
tailscale funnel --bg 5000
tailscale funnel status
```

Usa una instancia separada y datos ficticios si vas a exponer una demo. El flujo de reservas del cliente está implementado. El panel administrativo y el endurecimiento de la autenticación quedan fuera del alcance de esta demo.
