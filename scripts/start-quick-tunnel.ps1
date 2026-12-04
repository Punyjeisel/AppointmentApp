$ErrorActionPreference = "Stop"

$cloudflared = Get-Command cloudflared -ErrorAction SilentlyContinue
if (-not $cloudflared) {
    $fallback = "C:\Program Files (x86)\cloudflared\cloudflared.exe"
    if (Test-Path $fallback) {
        $cloudflaredPath = $fallback
    } else {
        throw "cloudflared no esta instalado o no esta disponible en PATH."
    }
} else {
    $cloudflaredPath = $cloudflared.Source
}

$healthUrl = "http://localhost:5000/health"
try {
    $health = Invoke-WebRequest $healthUrl -UseBasicParsing -TimeoutSec 5
    if ($health.StatusCode -ne 200) {
        throw "La API respondio con HTTP $($health.StatusCode)."
    }
} catch {
    throw "La API no esta disponible en $healthUrl. Inicia la API antes de ejecutar este script."
}

Write-Host "Publicando http://localhost:5000 mediante Cloudflare Quick Tunnel..."
Write-Host "La URL sera temporal y cambiara al reiniciar el tunel."
& $cloudflaredPath tunnel --url http://localhost:5000 --no-autoupdate
