# AppointmentApp

Aplicación full-stack de reservas de citas con ASP.NET Core, React, TypeScript, PostgreSQL y Entity Framework Core.

## Requisitos

- .NET SDK 10
- PostgreSQL
- Node.js y npm

## Configuración local

1. Crea `src/Presentacion/appsettings.Development.json` con tu conexión PostgreSQL local y, opcionalmente, las credenciales de Gmail SMTP. Este archivo no debe subirse a Git.
2. Aplica las migraciones:

```powershell
dotnet ef database update --project src/Core/AppointmentApp.Core.csproj --startup-project src/Presentacion/AppointmentApp.Presentacion.csproj
```

3. Instala y compila el frontend:

```powershell
cd frontend
npm ci
npm run lint
npm run build
Copy-Item dist\* ..\src\Presentacion\wwwroot -Recurse -Force
cd ..
```

4. Ejecuta la aplicación:

```powershell
$env:ASPNETCORE_ENVIRONMENT="Development"
dotnet run --project src/Presentacion/AppointmentApp.Presentacion.csproj --no-launch-profile --urls http://localhost:5000
```

Accesos locales:

- Aplicación: `http://localhost:5000`
- Swagger: `http://localhost:5000/swagger`
- Salud: `http://localhost:5000/health`

## Verificación

```powershell
dotnet test AppointmentApp.sln
dotnet build AppointmentApp.sln
```

Para compartir temporalmente la aplicación sin dominio, con Tailscale conectado y la API activa:

```powershell
tailscale funnel --bg 5000
tailscale funnel status
```

La PC servidor debe permanecer encendida, conectada y ejecutando PostgreSQL y la API.
